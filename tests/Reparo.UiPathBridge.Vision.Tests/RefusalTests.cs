using System.Diagnostics;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Vision.Tests;

[Trait("Category", "Vision")]
public sealed class RefusalTests : IDisposable
{
    private readonly Bench bench = new();

    [Fact]
    public void ABoxBeforeAnyScreenshotIsRefused()
    {
        var reply = bench.Act("left_single", new { start_box = bench.PadSpot(50, 50) });

        Assert.Equal(ActionReply.Refused("left_single", "there is no screenshot to aim in yet"), reply);
    }

    public static TheoryData<string, string, string> BadRequests => new()
    {
        { "teleport", "{}", "Unsupported action_type: teleport" },
        { "left_single", "{}", "start_box must be a list" },
        { "left_single", "{'start_box': '10,20'}", "start_box must be a list" },
        { "left_single", "{'start_box': [10, 20, 30]}", "start_box must have length 2 or 4" },
        { "left_double", "{'start_box': ['10', 20]}", "start_box must hold numbers" },
        { "right_single", "{'start_box': [-1, 20]}", "start_box aims outside the {size} screenshot" },
        { "hover", "{'start_box': [100000, 20]}", "start_box aims at ({width}, 20), outside the {size} screenshot" },
        { "drag", "{'start_box': {pad}}", "end_box must be a list" },
        { "scroll", "{'start_box': {pad}, 'direction': 'sideways'}", "Invalid scroll direction: sideways. Must be 'up', 'down', 'left', or 'right'." },
        { "type", "{'content': 5}", "content must be text" },
        { "hotkey", "{'hotkey': ' '}", "hotkey requires one or more keys" },
        { "hotkey", "{'hotkey': 'ctrl+banana'}", "unknown key 'banana'" },
        { "keydown", "{}", "requires a key" },
        { "keyup", "{'key': 'hyper'}", "unknown key 'hyper'" },
        { "wait", "{'seconds': -1}", "wait seconds must be non-negative" },
        { "wait", "{'duration': 'soon'}", "wait requires a numeric seconds/duration" },
    };

    [Theory]
    [MemberData(nameof(BadRequests))]
    public void ABadRequestIsRefusedWithTheReasonAndSendsNothing(string actionType, string inputs, string reason)
    {
        _ = bench.Screenshot();
        var monitor = bench.Monitor;
        var pad = bench.PadSpot(50, 50);
        string Filled(string text) => text
            .Replace("{pad}", $"[{pad[0]}, {pad[1]}]", StringComparison.Ordinal)
            .Replace("{size}", $"{monitor.Width}x{monitor.Height}", StringComparison.Ordinal)
            .Replace("{width}", $"{monitor.Width}", StringComparison.Ordinal);

        var reply = bench.ActJson(actionType, Filled(inputs));

        Assert.Equal(ActionReply.Refused(actionType, Filled(reason)), reply);
        Thread.Sleep(200);
        Assert.Empty(bench.Board.Pad.Seen);
        Assert.Empty(bench.Board.KeysDown);
    }

    [Fact]
    public void AWaitWaitsUntilTheRecoveryIsCanceled()
    {
        var waited = Stopwatch.StartNew();
        Assert.Equal(ActionReply.Done("wait"), bench.Act("wait", new { seconds = 0.3 }));
        Assert.True(waited.Elapsed >= TimeSpan.FromSeconds(0.3));

        using var canceled = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        waited.Restart();
        _ = bench.Act("wait", new { seconds = 30 }, canceled.Token);
        Assert.True(waited.Elapsed < TimeSpan.FromSeconds(5));
    }

    public void Dispose() => bench.Dispose();
}
