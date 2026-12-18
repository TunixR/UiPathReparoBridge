using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Reflection;
using System.Security;
using System.Text;
using System.Text.Json;

namespace Reparo.UiPathBridge.Core;

public sealed class RecoveryClient : IRecoveryClient
{
    private const string KeyHeader = "X-ROBOT-KEY";
    private const string AgentHeader = "X-AGENT-ID";

    // A redirect would hand the Robot key to another host.
    private static readonly HttpClient Http = new(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10) };

    private static readonly TimeSpan[] ConnectBackoff = { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4) };
    private static readonly string[] PayloadRejectedCodes = { "INVALID_RECOVERY_PAYLOAD", "UNSUPPORTED_CONTRACT_VERSION", "VALIDATION_ERROR" };
    private static readonly TimeSpan CloseGrace = TimeSpan.FromSeconds(2);

    // Reparo refuses a Robot key with HTTP 403 on the handshake. ClientWebSocket tells the status only from .NET 7 on, and
    // only when asked before connecting; on .NET 6 a refused key looks like any other refused handshake, and is retried.
    private static readonly PropertyInfo? CollectHttpResponseDetails = typeof(ClientWebSocketOptions).GetProperty("CollectHttpResponseDetails");
    private static readonly PropertyInfo? HttpStatusCodeOf = typeof(ClientWebSocket).GetProperty("HttpStatusCode");

    private readonly string baseUrl;
    private readonly SecureString robotKey;
    private readonly RecoveryLimits limits;
    private readonly Guid? evalAgentId;
    private readonly string endpoint;
    private readonly string refusal;

    public RecoveryClient(Uri baseUrl, SecureString robotKey, RecoveryLimits limits, Guid? evalAgentId)
    {
        this.baseUrl = baseUrl.AbsoluteUri.TrimEnd('/');
        this.robotKey = robotKey;
        this.limits = limits;
        this.evalAgentId = evalAgentId;
        (endpoint, refusal) = evalAgentId is null
            ? ("/recovery/robot_exception/ws", "Reparo rejected the Robot key (HTTP 403)")
            : ("/evals/recovery/ws", "Reparo rejected the Robot key or the eval agent id (HTTP 403)");
    }

    public async Task<RecoveryEnd> RecoverAsync(string payload, Modalities modalities, Action<TraceEventType, string> log, CancellationToken cancellation)
    {
        var url = new Uri($"ws{baseUrl["http".Length..]}{endpoint}");
        for (var attempt = 1; ; attempt++)
        {
            var socket = new ClientWebSocket();
            socket.Options.SetRequestHeader(KeyHeader, PlainKey());
            if (evalAgentId is { } agent)
            {
                socket.Options.SetRequestHeader(AgentHeader, agent.ToString());
            }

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
                    log(TraceEventType.Error, refusal);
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
                    return await ServeAsync(socket, payload, modalities, log, cancellation).ConfigureAwait(false);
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
            Headers = { { KeyHeader, PlainKey() } },
            Content = JsonContent.Create(new { success }),
        };
        using var response = await Http.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    private async Task<RecoveryEnd> ServeAsync(ClientWebSocket socket, string payload, Modalities modalities, Action<TraceEventType, string> log, CancellationToken cancellation)
    {
        try
        {
            // Sent once: a Recovery that loses its connection after this is over, so that Reparo never runs two.
            await socket.SendAsync(Encoding.UTF8.GetBytes(payload), WebSocketMessageType.Text, endOfMessage: true, cancellation).ConfigureAwait(false);
            return await AnswerUntilEndAsync(socket, modalities, log, cancellation).ConfigureAwait(false);
        }
        catch (WebSocketException)
        {
            log(TraceEventType.Warning, "Reparo dropped the connection before ending the Recovery");
            return new(RecoveryEnding.Unavailable);
        }
    }

    private async Task<RecoveryEnd> AnswerUntilEndAsync(ClientWebSocket socket, Modalities modalities, Action<TraceEventType, string> log, CancellationToken cancellation)
    {
        var sinceSent = Stopwatch.StartNew();
        while (true)
        {
            var (abort, wait) = limits.Deadline - sinceSent.Elapsed is { } deadlineLeft && deadlineLeft <= limits.SilenceTimeout
                ? (new Abort("RecoveryDeadlineExceeded", $"the Recovery deadline of {limits.Deadline?.TotalSeconds} s passed", RecoveryEnding.TimedOut),
                    deadlineLeft < TimeSpan.Zero ? TimeSpan.Zero : deadlineLeft)
                : (new Abort("RecoverySilenceTimeout", $"Reparo was silent for {limits.SilenceTimeout.TotalSeconds} s", RecoveryEnding.TimedOut),
                    limits.SilenceTimeout);
            var receiving = ReceiveAsync(socket, cancellation);
            if (!await WithinAsync(receiving, wait, cancellation).ConfigureAwait(false))
            {
                return await AbortAsync(socket, receiving, abort, log).ConfigureAwait(false);
            }

            var (kind, message) = await receiving.ConfigureAwait(false);
            if (kind == WebSocketMessageType.Close)
            {
                return Closed(log);
            }

            var type = message is { ValueKind: JsonValueKind.Object } && message.Value.TryGetProperty("type", out var typeField) && typeField.ValueKind == JsonValueKind.String
                ? typeField.GetString()
                : null;
            try
            {
                switch (type)
                {
                    case "ping":
                        break;
                    case "screenshot":
                        await socket.SendAsync(modalities.Screenshot(), WebSocketMessageType.Binary, endOfMessage: true, cancellation).ConfigureAwait(false);
                        break;
                    case "action":
                        var content = message!.Value.TryGetProperty("content", out var given) ? given : default;
                        var reply = JsonSerializer.SerializeToUtf8Bytes(modalities.Act(content, cancellation));
                        await socket.SendAsync(reply, WebSocketMessageType.Text, endOfMessage: true, cancellation).ConfigureAwait(false);
                        break;
                    case "done":
                        return DoneIn(message!.Value, type, "id", log);
                    case "eval_result":
                        return DoneIn(message!.Value, type, "exception_id", log);
                    case "error":
                        return ErrorIn(message!.Value, log);
                    default:
                        // Reparo may send a newer message type that asks for no answer (ADR 0001).
                        log(TraceEventType.Warning, $"Reparo sent a message the Bridge doesn't know ({type ?? "unreadable"}); skipped");
                        break;
                }
            }
            catch (SessionLostException lost)
            {
                var environmentFailure = new Abort("EnvironmentFailure", lost.Reason, RecoveryEnding.SessionLost);
                return await AbortAsync(socket, ReceiveAsync(socket, CancellationToken.None), environmentFailure, log).ConfigureAwait(false);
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

    private static async Task<RecoveryEnd> AbortAsync(ClientWebSocket socket, Task receiving, Abort abort, Action<TraceEventType, string> log)
    {
        log(TraceEventType.Warning, $"{abort.Description}; ending the Recovery");
        var message = JsonSerializer.SerializeToUtf8Bytes(new { type = "abort", error_code = abort.Code, error_description = abort.Description });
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
        return new(abort.Ending);
    }

    private static RecoveryEnd Closed(Action<TraceEventType, string> log)
    {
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

    private static RecoveryEnd DoneIn(JsonElement message, string type, string idField, Action<TraceEventType, string> log)
    {
        if (message.TryGetProperty(idField, out var id) && id.ValueKind == JsonValueKind.String && id.GetString() is { Length: > 0 } recoveryId
            && message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Object
            && BooleanIn(content, "success") is { } success
            && BooleanIn(content, "process_finished") is { } processFinished
            && content.TryGetProperty("continue_from_model_event_id", out var eventId) && eventId.ValueKind is JsonValueKind.String or JsonValueKind.Null
            && PassesIn(content) is { } passes
            && content.TryGetProperty("variables", out var variables) && variables.ValueKind == JsonValueKind.Object)
        {
            return new(success ? RecoveryEnding.Recovered : RecoveryEnding.Failed, new Done(recoveryId, processFinished, eventId.GetString(), passes, variables.Deserialize<Dictionary<string, JsonElement>>()!));
        }

        log(TraceEventType.Warning, $"Reparo sent a {type} the Bridge can't read");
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

    private sealed record Abort(string Code, string Description, RecoveryEnding Ending);

    private string PlainKey() => new NetworkCredential(string.Empty, robotKey).Password;
}
