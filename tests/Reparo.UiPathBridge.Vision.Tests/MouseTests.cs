using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Vision.Tests;

[Trait("Category", "Vision")]
public sealed class MouseTests : IDisposable
{
    private readonly Bench bench = new();

    public MouseTests()
    {
        _ = bench.Screenshot();
    }

    [Fact]
    public void ALeftClickPressesTheButtonAimedAt()
    {
        var reply = bench.Act("click", new { point = bench.PointOn(bench.OnScreen(form => form.Approve)) });

        Assert.Equal(ActionReply.Done("click"), reply);
        Bench.Eventually(() => bench.Board.Approvals == 1, "the click on Approve");
    }

    [Fact]
    public void EachClickLandsOnThePixelAimedAt()
    {
        Assert.Equal(ActionReply.Done("double_click"), bench.Act("double_click", new { point = bench.PadSpot(120, 80) }));
        Assert.Equal(ActionReply.Done("right_click"), bench.Act("right_click", new { point = bench.PadSpot(300, 350) }));

        Bench.Eventually(() => Seen("double Left ").Any(at => Bench.Near(at, 120, 80)), "the double click");
        Bench.Eventually(() => Seen("down Right ").Any(at => Bench.Near(at.Split(' ')[0], 300, 350)), "the right click");
    }

    [Fact]
    public void AHoverMovesThePointerOnly()
    {
        Assert.Equal(ActionReply.Done("hover"), bench.Act("hover", new { point = bench.PadSpot(200, 150) }));

        Bench.Eventually(() => Bench.Near(bench.Board.Pad.LastMove, 200, 150), "the move");
        Assert.Empty(Seen("down "));
    }

    [Fact]
    public void ADragHoldsTheLeftButtonFromOnePointToTheOther()
    {
        var reply = bench.Act("drag", new { start = bench.PadSpot(60, 60), end = bench.PadSpot(300, 320) });

        Assert.Equal(ActionReply.Done("drag"), reply);
        Bench.Eventually(() => Seen("up Left ").Any(at => Bench.Near(at, 300, 320)), "the release at the end");
        Assert.Contains(Seen("down Left "), at => Bench.Near(at.Split(' ')[0], 60, 60));
    }

    [Theory]
    [InlineData("down", "wheel -120")]
    [InlineData("up", "wheel 120")]
    [InlineData("right", "hwheel 120")]
    [InlineData("left", "hwheel -120")]
    public void AScrollTurnsTheWheelThreeNotchesOverThePoint(string direction, string notch)
    {
        var reply = bench.Act("scroll", new { point = bench.PadSpot(200, 200), direction });

        Assert.Equal(ActionReply.Done("scroll"), reply);
        Bench.Eventually(() => bench.Board.Pad.Seen.Count(seen => seen == notch) == 3, $"three notches {direction}");
        Assert.DoesNotContain(bench.Board.Pad.Seen, seen => seen.Contains("wheel", StringComparison.Ordinal) && seen != notch);
    }

    public void Dispose() => bench.Dispose();

    private IEnumerable<string> Seen(string what) =>
        bench.Board.Pad.Seen.Where(seen => seen.StartsWith(what, StringComparison.Ordinal)).Select(seen => seen[what.Length..]);
}
