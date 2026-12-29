using System.Text.Json;

namespace Reparo.UiPathBridge.Core.Vision;

internal static class PointInput
{
    /// <summary>
    /// The pixel of a <paramref name="width"/> × <paramref name="height"/> screenshot that the Point in
    /// <paramref name="field"/> names. Refuses one that isn't a Point, or that lies outside the screenshot.
    /// </summary>
    public static (int X, int Y) In(JsonElement inputs, string field, int width, int height)
    {
        if (!inputs.TryGetProperty(field, out var point) || point.ValueKind != JsonValueKind.Object
            || WholeNumberIn(point, "x") is not { } x || WholeNumberIn(point, "y") is not { } y)
        {
            throw new ActionRefusedException($"{field} must be a Point: whole numbers x and y");
        }

        return x >= 0 && x < width && y >= 0 && y < height
            ? (x, y)
            : throw new ActionRefusedException($"{field} is at ({x}, {y}), outside the {width}x{height} screenshot");
    }

    private static int? WholeNumberIn(JsonElement point, string axis) =>
        point.TryGetProperty(axis, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;
}
