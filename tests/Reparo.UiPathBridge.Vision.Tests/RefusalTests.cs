using System.Text.Json;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Vision.Tests;

[Trait("Category", "Vision")]
public sealed class RefusalTests : IDisposable
{
    private readonly Bench bench = new();

    [Fact]
    public void APointBeforeAnyScreenshotIsRefused()
    {
        var reply = bench.Act("click", new { point = bench.PadSpot(50, 50) });

        Assert.Equal(ActionReply.Refused("click", "there is no screenshot to aim in"), reply);
    }

    public static TheoryData<string, string, string> BadRequests => new()
    {
        { "click", "{}", "point must be a Point: whole numbers x and y" },
        { "click", "{'point': [10, 20]}", "point must be a Point: whole numbers x and y" },
        { "double_click", "{'point': {'x': 10}}", "point must be a Point: whole numbers x and y" },
        { "right_click", "{'point': {'x': 0.5, 'y': 20}}", "point must be a Point: whole numbers x and y" },
        { "hover", "{'point': {'x': -1, 'y': 20}}", "point is at (-1, 20), outside the {size} screenshot" },
        { "hover", "{'point': {'x': {width}, 'y': 20}}", "point is at ({width}, 20), outside the {size} screenshot" },
        { "drag", "{'start': {pad}}", "end must be a Point: whole numbers x and y" },
        { "scroll", "{'point': {pad}, 'direction': 'sideways'}", "Invalid scroll direction: sideways. Must be one of: up, down, left, right" },
        { "type_text", "{'content': 5}", "content must be text" },
        { "hotkey", "{'key': ' '}", "key must name one or more keys" },
        { "hotkey", "{'key': 'ctrl+banana'}", "unknown key 'banana'" },
        { "key_down", "{'key': ''}", "key must name a key" },
        { "key_up", "{'key': 'hyper'}", "unknown key 'hyper'" },
    };

    [Theory]
    [MemberData(nameof(BadRequests))]
    public void ABadRequestIsRefusedWithTheReasonAndSendsNothing(string actionType, string inputs, string reason)
    {
        _ = bench.Screenshot();
        var monitor = bench.Monitor;
        var pad = JsonSerializer.Serialize(bench.PadSpot(50, 50));
        string Filled(string text) => text
            .Replace("{pad}", pad, StringComparison.Ordinal)
            .Replace("{size}", $"{monitor.Width}x{monitor.Height}", StringComparison.Ordinal)
            .Replace("{width}", $"{monitor.Width}", StringComparison.Ordinal);

        var reply = bench.ActJson(actionType, Filled(inputs));

        Assert.Equal(ActionReply.Refused(actionType, Filled(reason)), reply);
        Thread.Sleep(200);
        Assert.Empty(bench.Board.Pad.Seen);
        Assert.Empty(bench.Board.KeysDown);
    }

    public void Dispose() => bench.Dispose();
}
