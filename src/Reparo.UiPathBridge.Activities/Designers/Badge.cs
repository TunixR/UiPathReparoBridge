using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Reparo.UiPathBridge.Activities;

internal sealed class Badge : Border
{
    public static readonly Color Attention = Colors.DarkOrange;
    private const byte Tint = 0x22;

    public Badge(string text, Color color)
    {
        Text = text;
        ToolTip = text;
        Background = new SolidColorBrush(Color.FromArgb(Tint, color.R, color.G, color.B));
        BorderBrush = new SolidColorBrush(color);
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(3);
        Padding = new Thickness(4, 0, 4, 0);
        Margin = new Thickness(0, 0, 4, 2);
        Child = new TextBlock { Text = text, FontSize = 11, Foreground = BorderBrush, MaxWidth = 320, TextTrimming = TextTrimming.CharacterEllipsis };
    }

    public string Text { get; }
}
