using System.Windows;
using System.Windows.Controls;

namespace Reparo.UiPathBridge.Activities;

internal sealed class ReparoForEachDesigner : BlockDesigner
{
    public ReparoForEachDesigner()
        : base(new BlockIcon(BlockIcon.ControlFlow)
            .Fill("M2,11 H4 A1,1 0 0 1 5,12 V14 A1,1 0 0 1 4,15 H2 A1,1 0 0 1 1,14 V12 A1,1 0 0 1 2,11 Z M7,11 H9 A1,1 0 0 1 10,12 V14 A1,1 0 0 1 9,15 H7 A1,1 0 0 1 6,14 V12 A1,1 0 0 1 7,11 Z M12,11 H14 A1,1 0 0 1 15,12 V14 A1,1 0 0 1 14,15 H12 A1,1 0 0 1 11,14 V12 A1,1 0 0 1 12,11 Z")
            .Line("M3,9 V7 A4,4 0 0 1 7,3 H9 A4,4 0 0 1 13,7")
            .Fill("M10,7 H16 L13,10 Z"))
    {
    }

    private protected override IEnumerable<UIElement> Parts() =>
        base.Parts().Prepend(new WrapPanel
        {
            Children =
            {
                Word("For each"), ExpressionBox.Of(ModelItem, nameof(ReparoForEach.Item)), Word("in"), ExpressionBox.Of(ModelItem, nameof(ReparoForEach.Over)),
            },
        });

    private static TextBlock Word(string word) => new() { Text = word, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2) };
}
