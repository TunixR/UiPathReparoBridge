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

    public static TheoryData<BoxWay> BoxWays => new() { BoxWay.Point, BoxWay.Rectangle, BoxWay.Fractions };

    [Theory]
    [MemberData(nameof(BoxWays))]
    public void ALeftClickPressesTheButtonAimedAt(BoxWay way)
    {
        var reply = bench.Act("left_single", new { start_box = bench.BoxOn(bench.OnScreen(form => form.Approve), way) });

        Assert.Equal(ActionReply.Done("left_single"), reply);
        Bench.Eventually(() => bench.Board.Approvals == 1, "the click on Approve");
    }

    [Theory]
    [MemberData(nameof(BoxWays))]
    public void EachClickLandsOnThePixelAimedAt(BoxWay way)
    {
        Assert.Equal(ActionReply.Done("left_double"), bench.Act("left_double", new { start_box = bench.PadSpot(120, 80, way) }));
        Assert.Equal(ActionReply.Done("right_single"), bench.Act("right_single", new { start_box = bench.PadSpot(300, 350, way) }));

        Bench.Eventually(() => Seen("double Left ").Any(at => Bench.Near(at, 120, 80)), "the double click");
        Bench.Eventually(() => Seen("down Right ").Any(at => Bench.Near(at.Split(' ')[0], 300, 350)), "the right click");
    }

    [Theory]
    [MemberData(nameof(BoxWays))]
    public void AHoverMovesThePointerOnly(BoxWay way)
    {
        Assert.Equal(ActionReply.Done("hover"), bench.Act("hover", new { start_box = bench.PadSpot(200, 150, way) }));

        Bench.Eventually(() => Bench.Near(bench.Board.Pad.LastMove, 200, 150), "the move");
        Assert.Empty(Seen("down "));
    }

    [Theory]
    [MemberData(nameof(BoxWays))]
    public void ADragHoldsTheLeftButtonFromOneBoxToTheOther(BoxWay way)
    {
        var reply = bench.Act("drag", new { start_box = bench.PadSpot(60, 60, way), end_box = bench.PadSpot(300, 320, way) });

        Assert.Equal(ActionReply.Done("drag"), reply);
        Bench.Eventually(() => Seen("up Left ").Any(at => Bench.Near(at, 300, 320)), "the release at the end");
        Assert.Contains(Seen("down Left "), at => Bench.Near(at.Split(' ')[0], 60, 60));
    }

    [Theory]
    [InlineData(BoxWay.Point, "down", "wheel -120")]
    [InlineData(BoxWay.Rectangle, "up", "wheel 120")]
    [InlineData(BoxWay.Fractions, "right", "hwheel 120")]
    [InlineData(BoxWay.Point, "left", "hwheel -120")]
    public void AScrollTurnsTheWheelThreeNotchesOverTheBox(BoxWay way, string direction, string notch)
    {
        var reply = bench.Act("scroll", new { start_box = bench.PadSpot(200, 200, way), direction });

        Assert.Equal(ActionReply.Done("scroll"), reply);
        Bench.Eventually(() => bench.Board.Pad.Seen.Count(seen => seen == notch) == 3, $"three notches {direction}");
        Assert.DoesNotContain(bench.Board.Pad.Seen, seen => seen.Contains("wheel", StringComparison.Ordinal) && seen != notch);
    }

    public void Dispose() => bench.Dispose();

    private IEnumerable<string> Seen(string what) =>
        bench.Board.Pad.Seen.Where(seen => seen.StartsWith(what, StringComparison.Ordinal)).Select(seen => seen[what.Length..]);
}
