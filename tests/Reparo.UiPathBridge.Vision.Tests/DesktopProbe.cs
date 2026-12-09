using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Vision.Tests;

/// <summary>CI runs the vision tests only on a machine where this passes: one with a desktop that takes input.</summary>
[Trait("Category", "Vision")]
public sealed class DesktopProbe
{
    [Fact]
    public void ThisMachineHasADesktopReparoCanDrive()
    {
        using var bench = new Bench();
        _ = bench.Screenshot();

        Assert.Equal(ActionReply.Done("left_single"), bench.Act("left_single", new { start_box = bench.BoxOn(bench.OnScreen(form => form.Approve), BoxWay.Point) }));

        Bench.Eventually(() => bench.Board.Approvals == 1, "a click on the board");
    }
}
