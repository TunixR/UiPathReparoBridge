using System.Drawing.Imaging;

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
        _ = bench.Act("hover", new { start_box = bench.BoxOn(bench.OnScreen(form => form.Approve), BoxWay.Point) });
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
        _ = bench.Act("hover", new { start_box = bench.PadSpot(100, 100) });
        var pad = bench.OnScreen(form => form.Pad);
        var monitor = bench.Monitor;

        using var screenshot = Decoded(bench.Screenshot());

        // The arrow's body is white, and the pad has no green at all.
        var tip = new Point(pad.Left - monitor.Left + 100, pad.Top - monitor.Top + 100);
        var underArrow = Enumerable.Range(0, 12).SelectMany(dx => Enumerable.Range(0, 18).Select(dy => screenshot.GetPixel(tip.X + dx, tip.Y + dy)));
        Assert.Contains(underArrow, pixel => pixel.G > 180);
    }

    public void Dispose() => bench.Dispose();

    private static Bitmap Decoded(byte[] jpeg) => new(new MemoryStream(jpeg));
}
