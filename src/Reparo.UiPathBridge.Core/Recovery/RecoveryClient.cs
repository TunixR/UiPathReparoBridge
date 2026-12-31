using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Security;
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

    private readonly string baseUrl;
    private readonly SecureString robotKey;
    private readonly RecoveryLimits limits;

    public RecoveryClient(Uri baseUrl, SecureString robotKey, RecoveryLimits limits)
    {
        this.baseUrl = baseUrl.AbsoluteUri.TrimEnd('/');
        this.robotKey = robotKey;
        this.limits = limits;
    }

    public async Task<RecoveryEnd> RecoverAsync(string payload, Modalities modalities, Action<TraceEventType, string> log, CancellationToken stopped, CancellationToken killed)
    {
        using var jobEnded = CancellationTokenSource.CreateLinkedTokenSource(stopped, killed);
        var job = new JobEnd(
            () => killed.IsCancellationRequested
            ? new Abort("JobKilled", "Orchestrator killed the job", RecoveryEnding.Killed)
            : new Abort("JobStopped", "Orchestrator stopped the job", RecoveryEnding.Stopped),
            jobEnded.Token);
        try
        {
            return await ConnectAsync(payload, modalities, log, job).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (job.Ended.IsCancellationRequested)
        {
            // Before the payload went out Reparo knows of no Recovery, so there is nothing to abort.
            var abort = job.Abort();
            log(TraceEventType.Warning, $"{abort.Description} before Reparo got the failure");
            return new(abort.Ending);
        }
    }

    private async Task<RecoveryEnd> ConnectAsync(string payload, Modalities modalities, Action<TraceEventType, string> log, JobEnd job)
    {
        var url = new Uri($"ws{baseUrl["http".Length..]}/recovery/robot_exception/ws");
        for (var attempt = 1; ; attempt++)
        {
            log(UiPathLevel.Trace, $"Connecting to Reparo (attempt {attempt} of {limits.ConnectAttempts})");
            var socket = new ClientWebSocket();
            socket.Options.SetRequestHeader(KeyHeader, PlainKey());
            socket.Options.CollectHttpResponseDetails = true;

            // The socket waits out the interval before it sends a Ping, then the timeout for the Pong: the two add up to the silence allowed.
            socket.Options.KeepAliveInterval = limits.SilenceTimeout / 2;
            socket.Options.KeepAliveTimeout = limits.SilenceTimeout / 2;
            string? why = null;
            try
            {
                // ClientWebSocket waits for a handshake as long as the server keeps the connection open.
                using var noAnswer = CancellationTokenSource.CreateLinkedTokenSource(job.Ended);
                noAnswer.CancelAfter(limits.SilenceTimeout);
                await socket.ConnectAsync(url, noAnswer.Token).ConfigureAwait(false);
            }
            catch (WebSocketException exception)
            {
                var status = socket.HttpStatusCode;
                socket.Dispose();
                if (status == HttpStatusCode.Forbidden)
                {
                    log(TraceEventType.Error, "Reparo rejected the Robot key (HTTP 403)");
                    return new(RecoveryEnding.KeyRejected);
                }

                why = status > 0 ? $"HTTP {(int)status}" : exception.WebSocketErrorCode.ToString();
            }
            catch (OperationCanceledException) when (!job.Ended.IsCancellationRequested)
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
                    return await ServeAsync(socket, payload, modalities, log, job).ConfigureAwait(false);
                }
            }

            if (attempt >= limits.ConnectAttempts)
            {
                log(TraceEventType.Warning, $"Could not connect to Reparo ({why}) in {attempt} attempts");
                return new(RecoveryEnding.Unavailable);
            }

            var backoff = ConnectBackoff[Math.Min(attempt, ConnectBackoff.Length) - 1];
            log(TraceEventType.Warning, $"Could not connect to Reparo ({why}); retrying in {backoff.TotalSeconds} s (attempt {attempt} of {limits.ConnectAttempts})");
            await Task.Delay(backoff, job.Ended).ConfigureAwait(false);
        }
    }

    public async Task ReportAsync(string recoveryId, bool success, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/recovery/report_result/{Uri.EscapeDataString(recoveryId)}")
        {
            Headers = { { KeyHeader, PlainKey() } },
            Content = JsonContent.Create(new { success }),
        };
        using var response = await Http.SendAsync(request, cancellation).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    private async Task<RecoveryEnd> ServeAsync(ClientWebSocket socket, string payload, Modalities modalities, Action<TraceEventType, string> log, JobEnd job)
    {
        log(TraceEventType.Information, "Connected to Reparo");
        try
        {
            // Sent once: a Recovery that loses its connection after this is over, so that Reparo never runs two.
            // ClientWebSocket aborts the connection when a send or receive is canceled, and Reparo must still get the abort.
            await socket.SendAsync(Encoding.UTF8.GetBytes(payload), WebSocketMessageType.Text, endOfMessage: true, CancellationToken.None).ConfigureAwait(false);
            return await AnswerUntilEndAsync(socket, modalities, log, job).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
        {
            if (LeftAPingUnanswered(exception.InnerException))
            {
                log(TraceEventType.Warning, $"Reparo was silent for {limits.SilenceTimeout.TotalSeconds} s; ending the Recovery");
                return new(RecoveryEnding.TimedOut);
            }

            log(TraceEventType.Warning, "Reparo dropped the connection before ending the Recovery");
            return new(RecoveryEnding.Unavailable);
        }
    }

    // The socket aborts itself over an unanswered Ping and gives this only as the cause of what it throws. Thrown directly,
    // the same code means that Reparo broke the WebSocket protocol.
    private static bool LeftAPingUnanswered(Exception? cause) =>
        cause is not null && (cause is WebSocketException { WebSocketErrorCode: WebSocketError.Faulted } || LeftAPingUnanswered(cause.InnerException));

    private async Task<RecoveryEnd> AnswerUntilEndAsync(ClientWebSocket socket, Modalities modalities, Action<TraceEventType, string> log, JobEnd job)
    {
        var sinceSent = Stopwatch.StartNew();
        var receiving = StartReceiving(socket);
        while (true)
        {
            var received = await WithinAsync(receiving, DeadlineLeft(sinceSent.Elapsed), job.Ended).ConfigureAwait(false);
            if (!received)
            {
                var abort = job.Ended.IsCancellationRequested
                    ? job.Abort()
                    : new Abort("RecoveryDeadlineExceeded", $"the Recovery deadline of {limits.Deadline?.TotalSeconds} s passed", RecoveryEnding.TimedOut);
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
            if (type == "done")
            {
                return DoneIn(message!.Value, log);
            }

            if (type == "error")
            {
                return ErrorIn(message!.Value, log);
            }

            // The socket answers Reparo's Pings, and sees its Pongs, only while a receive is pending.
            receiving = StartReceiving(socket);
            if (job.Ended.IsCancellationRequested)
            {
                return await AbortAsync(socket, receiving, job.Abort(), log).ConfigureAwait(false);
            }

            try
            {
                switch (type)
                {
                    case "observe":
                        var observation = modalities.Observe(job.Ended);
                        await SendObservationAsync(socket, observation).ConfigureAwait(false);
                        log(UiPathLevel.Trace, ObservationText(observation));
                        break;
                    case "action":
                        var content = message!.Value.TryGetProperty("content", out var given) ? given : default;
                        var reply = modalities.Act(content);
                        await socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(reply), WebSocketMessageType.Text, endOfMessage: true, CancellationToken.None).ConfigureAwait(false);
                        log(UiPathLevel.Trace, ActionText(content, reply));
                        break;
                    default:
                        // Reparo may send a newer message type that asks for no answer (ADR 0001).
                        log(TraceEventType.Warning, $"Reparo sent a message the Bridge doesn't know ({type ?? "unreadable"}); skipped");
                        break;
                }
            }
            catch (SessionLostException lost)
            {
                var environmentFailure = new Abort("EnvironmentFailure", lost.Reason, RecoveryEnding.SessionLost);
                return await AbortAsync(socket, receiving, environmentFailure, log).ConfigureAwait(false);
            }
        }
    }

    private TimeSpan DeadlineLeft(TimeSpan passed) =>
        limits.Deadline is not { } deadline ? Timeout.InfiniteTimeSpan
        : deadline > passed ? deadline - passed
        : TimeSpan.Zero;

    private static async Task SendObservationAsync(ClientWebSocket socket, Observation observation)
    {
        var frame = JsonSerializer.SerializeToUtf8Bytes(new { text = observation.Text, image = observation.Jpeg is null ? null : new { media_type = "image/jpeg" } });
        await socket.SendAsync(frame, WebSocketMessageType.Text, endOfMessage: true, CancellationToken.None).ConfigureAwait(false);
        if (observation.Jpeg is { } jpeg)
        {
            await socket.SendAsync(jpeg, WebSocketMessageType.Binary, endOfMessage: true, CancellationToken.None).ConfigureAwait(false);
        }
    }

    // The text is what the UI shows, so only its length is logged.
    private static string ObservationText(Observation observation) =>
        $"Observation sent: {(observation.Jpeg is { } jpeg ? $"a screenshot of {jpeg.Length} bytes" : "no screenshot")}{(observation.Text is { } text ? $", text of {text.Length} characters" : "")}";

    // What Reparo typed is never logged, only how long it is.
    private static string ActionText(JsonElement content, ActionReply reply)
    {
        var typed = content.ValueKind == JsonValueKind.Object
            && content.TryGetProperty("action_inputs", out var inputs) && inputs.ValueKind == JsonValueKind.Object
            && inputs.TryGetProperty("content", out var text) && text.ValueKind == JsonValueKind.String
            ? $", typed {text.GetString()!.Length} characters"
            : "";
        return $"Recovery action {reply.ActionType} {(reply.Success ? "done" : "refused")}{typed}";
    }

    private static async Task<bool> WithinAsync(Task task, TimeSpan wait, CancellationToken jobEnded)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(jobEnded);
        var finished = await Task.WhenAny(task, Task.Delay(wait, timer.Token)).ConfigureAwait(false) == task;
        timer.Cancel();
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
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
        {
            log(TraceEventType.Warning, "Reparo dropped the connection before it got the abort");
        }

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

    private static RecoveryEnd DoneIn(JsonElement message, Action<TraceEventType, string> log)
    {
        if (message.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String && id.GetString() is { Length: > 0 } recoveryId
            && message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Object
            && BooleanIn(content, "success") is { } success
            && BooleanIn(content, "process_finished") is { } processFinished
            && content.TryGetProperty("continue_from_task_id", out var taskId) && taskId.ValueKind is JsonValueKind.String or JsonValueKind.Null
            && PassesIn(content) is { } passes
            && content.TryGetProperty("variables", out var variables) && variables.ValueKind == JsonValueKind.Object)
        {
            return new(success ? RecoveryEnding.Recovered : RecoveryEnding.Failed, new Done(recoveryId, processFinished, taskId.GetString(), passes, variables.Deserialize<Dictionary<string, JsonElement>>()!));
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

    private static Task<(WebSocketMessageType Kind, JsonElement? Message)> StartReceiving(ClientWebSocket socket)
    {
        var receiving = ReceiveAsync(socket);

        // The receive ends with an exception once the socket is disposed, and nobody may wait for it any more.
        _ = receiving.ContinueWith(ended => ended.Exception, TaskScheduler.Default);
        return receiving;
    }

    private static async Task<(WebSocketMessageType Kind, JsonElement? Message)> ReceiveAsync(ClientWebSocket socket)
    {
        using var message = new MemoryStream();
        var buffer = new byte[4096];
        WebSocketReceiveResult frame;
        do
        {
            frame = await socket.ReceiveAsync(buffer, CancellationToken.None).ConfigureAwait(false);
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

    private sealed record JobEnd(Func<Abort> Abort, CancellationToken Ended);

    private string PlainKey() => new NetworkCredential(string.Empty, robotKey).Password;
}
