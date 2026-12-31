using System.Drawing.Imaging;
using System.Text.Json;
using Reparo.UiPathBridge.Core;
using Reparo.UiPathBridge.Core.Vision;

namespace Reparo.UiPathBridge.Vision.Tests;

[Trait("Category", "Vision")]
public sealed class ScreenshotTests : IDisposable
{
    private readonly Bench bench = new();

    [Fact]
    public void TheScreenshotIsTheWholeMonitorInPhysicalPixels()
    {
        using var screenshot = Decoded(bench.Screenshot());

        Assert.Equal(ImageFormat.Jpeg.Guid, screenshot.RawFormat.Guid);
        Assert.Equal(bench.Monitor.Size, screenshot.Size);
    }

    [Fact]
    public void TheScreenshotShowsWhatIsOnTheMonitorWhereItIs()
    {
        _ = bench.Screenshot();
        _ = bench.Act("hover", new { point = bench.PointOn(bench.OnScreen(form => form.Approve)) });
        var pad = bench.OnScreen(form => form.Pad);
        var monitor = bench.Monitor;

        using var screenshot = Decoded(bench.Screenshot());

        var pixel = screenshot.GetPixel(pad.Left - monitor.Left + 20, pad.Top - monitor.Top + 20);
        Assert.True(pixel is { R: > 200, G: < 60, B: > 200 }, $"the pad is magenta, not {pixel}");
    }

    [Fact]
    public void ThePointerIsDrawnIn()
    {
        _ = bench.Screenshot();
        _ = bench.Act("hover", new { point = bench.PadSpot(100, 100) });
        var pad = bench.OnScreen(form => form.Pad);
        var monitor = bench.Monitor;

        using var screenshot = Decoded(bench.Screenshot());

        // The arrow's body is white, and the pad has no green at all.
        var tip = new Point(pad.Left - monitor.Left + 100, pad.Top - monitor.Top + 100);
        var underArrow = Enumerable.Range(0, 12).SelectMany(dx => Enumerable.Range(0, 18).Select(dy => screenshot.GetPixel(tip.X + dx, tip.Y + dy)));
        Assert.Contains(underArrow, pixel => pixel.G > 180);
    }

    [Fact]
    public void AScreenThatCannotBeCapturedIsToldInTextAndLeavesNoOlderScreenshotToAimIn()
    {
        var blind = false;
        var logged = new List<string>();
        var modality = new VisionModality(TypeMethod.Keys, (_, message) => logged.Add(message)) { Capture = display => blind ? null : Jpeg.Of(display) };
        Assert.NotNull(modality.Observe().Jpeg);
        blind = true;

        Assert.Equal(new Observation("The screen could not be captured.", Jpeg: null), modality.Observe());
        _ = modality.Observe();

        var reply = modality.Act("click", JsonSerializer.SerializeToElement(new { point = new { x = 20, y = 20 } }));
        Assert.Equal(ActionReply.Refused("click", "there is no screenshot to aim in"), reply);
        Assert.Single(logged, message => message.StartsWith("The screen could not be captured", StringComparison.Ordinal));
    }

    public void Dispose() => bench.Dispose();

    private static Bitmap Decoded(byte[] jpeg) => new(new MemoryStream(jpeg));
}
