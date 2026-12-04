using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace Reparo.UiPathBridge.Core;

public sealed class RecoveryClient : IRecoveryClient
{
    private const string KeyHeader = "X-ROBOT-KEY";

    // A redirect would hand the Robot key to another host.
    private static readonly HttpClient Http = new(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10) };

    private readonly string baseUrl;
    private readonly string robotKey;

    public RecoveryClient(Uri baseUrl, string robotKey)
    {
        this.baseUrl = baseUrl.AbsoluteUri.TrimEnd('/');
        this.robotKey = robotKey;
    }

    public async Task<Done?> RecoverAsync(string payload, CancellationToken cancellation)
    {
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader(KeyHeader, robotKey);
        var webSocketUrl = "ws" + baseUrl["http".Length..];
        await socket.ConnectAsync(new($"{webSocketUrl}/recovery/robot_exception/ws"), cancellation).ConfigureAwait(false);
        await socket.SendAsync(Encoding.UTF8.GetBytes(payload), WebSocketMessageType.Text, endOfMessage: true, cancellation).ConfigureAwait(false);
        while (true)
        {
            var message = await ReceiveAsync(socket, cancellation).ConfigureAwait(false);
            switch (message?.GetProperty("type").GetString())
            {
                case "ping":
                    break;
                case "done":
                    return DoneIn(message.Value);
                default:
                    return null;
            }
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

    private static async Task<JsonElement?> ReceiveAsync(ClientWebSocket socket, CancellationToken cancellation)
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

        return frame.MessageType == WebSocketMessageType.Close
            ? null
            : JsonSerializer.Deserialize<JsonElement>(message.ToArray());
    }

    private static Done DoneIn(JsonElement message)
    {
        var content = message.GetProperty("content");
        return new(
            message.GetProperty("id").GetString()!,
            content.GetProperty("success").GetBoolean(),
            content.GetProperty("process_finished").GetBoolean(),
            content.GetProperty("continue_from_model_event_id").GetString());
    }
}
