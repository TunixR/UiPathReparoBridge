using System.Windows.Media;

namespace Reparo.UiPathBridge.Activities.Tests;

/// <summary>What Studio 26.10 paints behind the header and body of a block that isn't selected, in its light and dark themes.</summary>
internal static class StudioTheme
{
    // What WCAG 2 asks of icons and borders. No single color reaches it on a selected block's header in both themes.
    public const double ReadableContrast = 3;

    private static readonly Color[] BehindBlocks =
    {
        Color.FromRgb(0xF7, 0xF7, 0xF7), Color.FromRgb(0xFF, 0xFF, 0xFF),
        Color.FromRgb(0x27, 0x31, 0x39), Color.FromRgb(0x18, 0x20, 0x27),
    };

    public static double LowestContrast(Color color) => BehindBlocks.Min(behind => Contrast(color, behind));

    private static double Contrast(Color one, Color other)
    {
        var (light, dark) = (Math.Max(Luminance(one), Luminance(other)), Math.Min(Luminance(one), Luminance(other)));
        return (light + 0.05) / (dark + 0.05);
    }

    private static double Luminance(Color color) => (0.2126 * color.ScR) + (0.7152 * color.ScG) + (0.0722 * color.ScB);
}
