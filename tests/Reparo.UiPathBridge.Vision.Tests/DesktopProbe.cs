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

        Assert.Equal(ActionReply.Done("click"), bench.Act("click", new { point = bench.PointOn(bench.OnScreen(form => form.Approve)) }));

        Bench.Eventually(() => bench.Board.Approvals == 1, "a click on the board");
    }
}
