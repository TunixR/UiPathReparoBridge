using System.Text.Json;

namespace Reparo.UiPathBridge.Core.Vision;

internal static class Box
{
    /// <summary>
    /// The pixel of a <paramref name="width"/> × <paramref name="height"/> screenshot that the <c>[x, y]</c> or
    /// <c>[x1, y1, x2, y2]</c> box in <paramref name="field"/> aims at: its centre. On each axis, values all within 0–1
    /// are fractions of the screenshot. Refuses a box that isn't one, or that aims outside the screenshot.
    /// </summary>
    public static (int X, int Y) CentreIn(JsonElement inputs, string field, int width, int height)
    {
        if (!inputs.TryGetProperty(field, out var box) || box.ValueKind != JsonValueKind.Array)
        {
            throw new ActionRefusedException($"{field} must be a list");
        }

        var values = box.EnumerateArray().Select(value => value.ValueKind == JsonValueKind.Number ? value.GetDouble() : double.NaN).ToList();
        if (values.Any(double.IsNaN))
        {
            throw new ActionRefusedException($"{field} must hold numbers");
        }

        if (values.Any(value => value < 0))
        {
            throw new ActionRefusedException($"{field} aims outside the {width}x{height} screenshot");
        }

        var (x1, y1, x2, y2) = values.Count switch
        {
            2 => (values[0], values[1], values[0], values[1]),
            4 => (values[0], values[1], values[2], values[3]),
            _ => throw new ActionRefusedException($"{field} must have length 2 or 4"),
        };
        var x = Axis(x1, x2, width);
        var y = Axis(y1, y2, height);
        if (x >= width || y >= height)
        {
            throw new ActionRefusedException($"{field} aims at ({x}, {y}), outside the {width}x{height} screenshot");
        }

        return (x, y);
    }

    private static int Axis(double low, double high, int extent)
    {
        var centre = (low + high) / 2;
        if (low > 1 || high > 1)
        {
            return centre >= extent ? extent : (int)Math.Floor(centre);
        }

        // A fraction of exactly 1 is the far edge, which is the last pixel, not one past it.
        return Math.Min(extent - 1, (int)Math.Floor(centre * extent));
    }
}
