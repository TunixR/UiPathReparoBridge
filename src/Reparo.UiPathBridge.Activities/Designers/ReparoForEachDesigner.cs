using System.Windows;
using System.Windows.Controls;

namespace Reparo.UiPathBridge.Activities;

internal sealed class ReparoForEachDesigner : BlockDesigner
{
    public ReparoForEachDesigner()
        : base("F", BlockIcon.ControlFlow)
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
