using System.Text.Json;

namespace Reparo.UiPathBridge.Core.Vision;

/// <summary>A point on the virtual desktop, in physical pixels, that a box aimed at and that passed every check on its target.</summary>
internal readonly struct AimedPoint
{
    private AimedPoint(int x, int y)
    {
        X = x;
        Y = y;
    }

    public int X { get; }

    public int Y { get; }

    /// <summary>
    /// Aims the box in <paramref name="field"/> at <paramref name="screenshot"/>, the monitor as the last screenshot saw
    /// it. Refuses it when there was no screenshot, when the monitor moved or changed size since, when the box isn't
    /// one or aims outside, and when the window there runs elevated.
    /// </summary>
    public static AimedPoint At(JsonElement inputs, string field, Display? screenshot)
    {
        if (screenshot is null)
        {
            throw new ActionRefusedException("there is no screenshot to aim in yet");
        }

        if (Display.Named(screenshot.Device) != screenshot)
        {
            throw new ActionRefusedException("the screen changed since the screenshot");
        }

        var (x, y) = Box.CentreIn(inputs, field, screenshot.Width, screenshot.Height);
        var point = new AimedPoint(screenshot.Left + x, screenshot.Top + y);
        Elevation.CheckWindowAt(point.X, point.Y);
        return point;
    }

    /// <summary>The point <paramref name="step"/> of <paramref name="steps"/> along the line to <paramref name="end"/>, which lies between two aimed points.</summary>
    public AimedPoint Towards(AimedPoint end, int step, int steps) =>
        new(X + ((end.X - X) * step / steps), Y + ((end.Y - Y) * step / steps));
}
