using System.Windows;
using System.Windows.Media;

namespace Reparo.UiPathBridge.Activities;

/// <summary>A drawing on a 16 by 16 grid, in the path syntax of WPF and SVG.</summary>
internal sealed class BlockIcon
{
    public static readonly Color ControlFlow = Color.FromRgb(0x5E, 0x79, 0x91);

    // A brush stretches what is drawn, so without this an icon narrower than the grid would be distorted.
    private readonly DrawingGroup drawing = new() { Children = { new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 16, 16))) } };

    public BlockIcon(Color color) => Color = color;

    public Color Color { get; }

    public BlockIcon Fill(string path, Color? color = null)
    {
        drawing.Children.Add(new GeometryDrawing(new SolidColorBrush(color ?? Color), null, Geometry.Parse(path)));
        return this;
    }

    public BlockIcon Line(string path, Color? color = null)
    {
        drawing.Children.Add(new GeometryDrawing(null, new Pen(new SolidColorBrush(color ?? Color), 2), Geometry.Parse(path)));
        return this;
    }

    public DrawingBrush ToBrush()
    {
        var brush = new DrawingBrush(drawing);
        brush.Freeze();
        return brush;
    }
}
