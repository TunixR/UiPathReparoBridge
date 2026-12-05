using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace Reparo.UiPathBridge.Core;

public sealed class RecoveryClient : IRecoveryClient
{
    private const string KeyHeader = "X-ROBOT-KEY";

    // A redirect would hand the Robot key to another host.
    private static readonly HttpClient Http = new(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10) };

    private static readonly TimeSpan[] ConnectBackoff = { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4) };
    private static readonly string[] PayloadRejectedCodes = { "INVALID_RECOVERY_PAYLOAD", "UNSUPPORTED_CONTRACT_VERSION" };
    private static readonly TimeSpan CloseGrace = TimeSpan.FromSeconds(2);

    // Reparo refuses a Robot key with HTTP 403 on the handshake. ClientWebSocket tells the status only from .NET 7 on, and
    // only when asked before connecting; on .NET 6 a refused key looks like any other refused handshake, and is retried.
    private static readonly PropertyInfo? CollectHttpResponseDetails = typeof(ClientWebSocketOptions).GetProperty("CollectHttpResponseDetails");
    private static readonly PropertyInfo? HttpStatusCodeOf = typeof(ClientWebSocket).GetProperty("HttpStatusCode");

    private readonly string baseUrl;
    private readonly string robotKey;
    private readonly RecoveryLimits limits;

    public RecoveryClient(Uri baseUrl, string robotKey, RecoveryLimits limits)
    {
        this.baseUrl = baseUrl.AbsoluteUri.TrimEnd('/');
        this.robotKey = robotKey;
        this.limits = limits;
    }

    private enum Abort
    {
        SilenceTimeout,
        DeadlineExceeded,
    }

    public async Task<RecoveryEnd> RecoverAsync(string payload, Action<TraceEventType, string> log, CancellationToken cancellation)
    {
        var url = new Uri($"ws{baseUrl["http".Length..]}/recovery/robot_exception/ws");
        for (var attempt = 1; ; attempt++)
        {
            var socket = new ClientWebSocket();
            socket.Options.SetRequestHeader(KeyHeader, robotKey);
            CollectHttpResponseDetails?.SetValue(socket.Options, true);
            string? why = null;
            try
            {
                // ClientWebSocket waits for a handshake as long as the server keeps the connection open.
                using var noAnswer = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                noAnswer.CancelAfter(limits.SilenceTimeout);
                await socket.ConnectAsync(url, noAnswer.Token).ConfigureAwait(false);
            }
            catch (WebSocketException exception)
            {
                var status = (HttpStatusCode?)HttpStatusCodeOf?.GetValue(socket);
                socket.Dispose();
                if (status == HttpStatusCode.Forbidden)
                {
                    log(TraceEventType.Error, "Reparo rejected the Robot key (HTTP 403)");
                    return new(RecoveryEnding.KeyRejected);
                }

                why = status > 0 ? $"HTTP {(int)status}" : exception.WebSocketErrorCode.ToString();
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
                socket.Dispose();
                why = $"no answer in {limits.SilenceTimeout.TotalSeconds} s";
            }
            catch
            {
                socket.Dispose();
                throw;
            }

            if (why is null)
            {
                using (socket)
                {
                    return await ServeAsync(socket, payload, log, cancellation).ConfigureAwait(false);
                }
            }

            if (attempt >= limits.ConnectAttempts)
            {
                log(TraceEventType.Warning, $"Could not connect to Reparo ({why}) in {attempt} attempts");
                return new(RecoveryEnding.Unavailable);
            }

            var backoff = ConnectBackoff[Math.Min(attempt, ConnectBackoff.Length) - 1];
            log(TraceEventType.Warning, $"Could not connect to Reparo ({why}); retrying in {backoff.TotalSeconds} s (attempt {attempt} of {limits.ConnectAttempts})");
            await Task.Delay(backoff, cancellation).ConfigureAwait(false);
        }
    }

    public async Task ReportAsync(string recoveryId, bool success)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/recovery/report_result/{Uri.EscapeDataString(recoveryId)}")
        {
            Headers = { { KeyHeader, robotKey } },
            Content = JsonContent.Create(new { success }),
        };
        using var response = await Http.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    private async Task<RecoveryEnd> ServeAsync(ClientWebSocket socket, string payload, Action<TraceEventType, string> log, CancellationToken cancellation)
    {
        try
        {
            // Sent once: a Recovery that loses its connection after this is over, so that Reparo never runs two.
            await socket.SendAsync(Encoding.UTF8.GetBytes(payload), WebSocketMessageType.Text, endOfMessage: true, cancellation).ConfigureAwait(false);
            return await AnswerUntilEndAsync(socket, log, cancellation).ConfigureAwait(false);
        }
        catch (WebSocketException)
        {
            log(TraceEventType.Warning, "Reparo dropped the connection before ending the Recovery");
            return new(RecoveryEnding.Unavailable);
        }
    }

    private async Task<RecoveryEnd> AnswerUntilEndAsync(ClientWebSocket socket, Action<TraceEventType, string> log, CancellationToken cancellation)
    {
        var sinceSent = Stopwatch.StartNew();
        while (true)
        {
            var deadlineLeft = limits.Deadline - sinceSent.Elapsed;
            var abort = limits.SilenceTimeout < deadlineLeft ? Abort.SilenceTimeout : Abort.DeadlineExceeded;
            var wait = abort == Abort.SilenceTimeout ? limits.SilenceTimeout : TimeSpan.FromTicks(Math.Max(deadlineLeft.Ticks, 0));
            var receiving = ReceiveAsync(socket, cancellation);
            if (!await WithinAsync(receiving, wait, cancellation).ConfigureAwait(false))
            {
                return await AbortAsync(socket, receiving, abort, log).ConfigureAwait(false);
            }

            var (kind, message) = await receiving.ConfigureAwait(false);
            if (kind == WebSocketMessageType.Close)
            {
                return Closed(socket.CloseStatus, log);
            }

            var type = message is { ValueKind: JsonValueKind.Object } && message.Value.TryGetProperty("type", out var typeField) && typeField.ValueKind == JsonValueKind.String
                ? typeField.GetString()
                : null;
            switch (type)
            {
                case "ping":
                    break;
                case "done":
                    return DoneIn(message!.Value, log);
                case "error":
                    return ErrorIn(message!.Value, log);
                default:
                    // Reparo may send a newer message type that asks for no answer (ADR 0001).
                    log(TraceEventType.Warning, $"Reparo sent a message the Bridge doesn't know ({type ?? "unreadable"}); skipped");
                    break;
            }
        }
    }

    private static async Task<bool> WithinAsync(Task task, TimeSpan wait, CancellationToken cancellation)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var finished = await Task.WhenAny(task, Task.Delay(wait, timer.Token)).ConfigureAwait(false) == task;
        timer.Cancel();
        cancellation.ThrowIfCancellationRequested();
        return finished;
    }

    private async Task<RecoveryEnd> AbortAsync(ClientWebSocket socket, Task receiving, Abort abort, Action<TraceEventType, string> log)
    {
        var (code, description) = abort switch
        {
            Abort.SilenceTimeout => ("RecoverySilenceTimeout", $"Reparo was silent for {limits.SilenceTimeout.TotalSeconds} s"),
            Abort.DeadlineExceeded => ("RecoveryDeadlineExceeded", $"the Recovery deadline of {limits.Deadline.TotalSeconds} s passed"),
        };
        log(TraceEventType.Warning, $"{description}; ending the Recovery");
        var message = JsonSerializer.SerializeToUtf8Bytes(new { type = "abort", error_code = code, error_description = description });
        try
        {
            await socket.SendAsync(message, WebSocketMessageType.Text, endOfMessage: true, CancellationToken.None).ConfigureAwait(false);
            await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None).ConfigureAwait(false);

            // Closing the socket before Reparo has read the abort could throw the abort away.
            _ = await Task.WhenAny(receiving, Task.Delay(CloseGrace)).ConfigureAwait(false);
        }
        catch (WebSocketException)
        {
            log(TraceEventType.Warning, "Reparo dropped the connection before it got the abort");
        }

        // The receive ends with an exception once the socket is disposed, and nobody waits for it any more.
        _ = receiving.ContinueWith(ended => ended.Exception, TaskScheduler.Default);
        return new(RecoveryEnding.TimedOut);
    }

    private static RecoveryEnd Closed(WebSocketCloseStatus? status, Action<TraceEventType, string> log)
    {
        // A server that accepts the socket before checking the key refuses it with this close.
        if (status == WebSocketCloseStatus.PolicyViolation)
        {
            log(TraceEventType.Error, "Reparo rejected the Robot key (close 1008)");
            return new(RecoveryEnding.KeyRejected);
        }

        log(TraceEventType.Warning, "Reparo closed the connection before ending the Recovery");
        return new(RecoveryEnding.Unavailable);
    }

    private static RecoveryEnd ErrorIn(JsonElement message, Action<TraceEventType, string> log)
    {
        var code = message.TryGetProperty("code", out var field) && field.ValueKind == JsonValueKind.String ? field.GetString() : null;
        if (PayloadRejectedCodes.Contains(code))
        {
            log(TraceEventType.Error, $"Reparo rejected the payload ({code})");
            return new(RecoveryEnding.PayloadRejected);
        }

        log(TraceEventType.Warning, $"Reparo ended the Recovery with error {code ?? "without a code"}");
        return new(RecoveryEnding.Unavailable);
    }

    private static RecoveryEnd DoneIn(JsonElement message, Action<TraceEventType, string> log)
    {
        if (message.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String && id.GetString() is { Length: > 0 } recoveryId
            && message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Object
            && BooleanIn(content, "success") is { } success
            && BooleanIn(content, "process_finished") is { } processFinished
            && content.TryGetProperty("continue_from_model_event_id", out var eventId) && eventId.ValueKind is JsonValueKind.String or JsonValueKind.Null
            && PassesIn(content) is { } passes
            && content.TryGetProperty("variables", out var variables) && variables.ValueKind == JsonValueKind.Object)
        {
            return new(success ? RecoveryEnding.Recovered : RecoveryEnding.Failed, new Done(recoveryId, processFinished, eventId.GetString(), passes));
        }

        log(TraceEventType.Warning, "Reparo sent a done the Bridge can't read");
        return new(RecoveryEnding.Unavailable);
    }

    private static bool? BooleanIn(JsonElement content, string name) =>
        content.TryGetProperty(name, out var field) && field.ValueKind is JsonValueKind.True or JsonValueKind.False ? field.GetBoolean() : null;

    private static IReadOnlyList<int>? PassesIn(JsonElement content)
    {
        if (!content.TryGetProperty("loop_iteration", out var field) || field.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var passes = new List<int>();
        foreach (var pass in field.EnumerateArray())
        {
            if (pass.ValueKind != JsonValueKind.Number || !pass.TryGetInt32(out var number))
            {
                return null;
            }

            passes.Add(number);
        }

        return passes;
    }

    private static async Task<(WebSocketMessageType Kind, JsonElement? Message)> ReceiveAsync(ClientWebSocket socket, CancellationToken cancellation)
    {
        using var message = new MemoryStream();
        var buffer = new byte[4096];
        WebSocketReceiveResult frame;
        do
        {
            frame = await socket.ReceiveAsync(buffer, cancellation).ConfigureAwait(false);
            message.Write(buffer, 0, frame.Count);
        }
        while (!frame.EndOfMessage);

        if (frame.MessageType != WebSocketMessageType.Text)
        {
            return (frame.MessageType, null);
        }

        try
        {
            return (frame.MessageType, JsonSerializer.Deserialize<JsonElement>(message.ToArray()));
        }
        catch (JsonException)
        {
            return (frame.MessageType, null);
        }
    }
}
