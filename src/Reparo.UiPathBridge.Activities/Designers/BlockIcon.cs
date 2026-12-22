using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Reparo.UiPathBridge.Activities;

internal static class BlockIcon
{
    public static readonly Color ControlFlow = Color.FromRgb(0x5A, 0x5A, 0x5A);

    private const double Side = 16;

    public static DrawingBrush Of(string letters, Color color)
    {
        var text = new FormattedText(
            letters, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Bold"), letters.Length > 1 ? 8 : 11, Brushes.White, pixelsPerDip: 1);
        var icon = new DrawingGroup
        {
            Children =
            {
                new GeometryDrawing(new SolidColorBrush(color), null, new RectangleGeometry(new Rect(0, 0, Side, Side), 3, 3)),
                new GeometryDrawing(Brushes.White, null, text.BuildGeometry(new Point((Side - text.Width) / 2, (Side - text.Height) / 2))),
            },
        };
        icon.Freeze();
        return new DrawingBrush(icon);
    }
}
