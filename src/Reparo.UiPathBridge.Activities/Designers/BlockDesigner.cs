using System.Activities;
using System.Activities.Presentation;
using System.Activities.Presentation.Model;
using System.Activities.Presentation.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

namespace Reparo.UiPathBridge.Activities;

internal abstract class BlockDesigner : ActivityDesigner
{
    private readonly WrapPanel badges = new() { Margin = new Thickness(0, 0, 0, 4) };
    private readonly List<(TextBlock Hint, ModelItemCollection Blocks)> hints = new();
    private readonly Color color;

    private protected BlockDesigner(string letters, Color color)
    {
        this.color = color;
        Icon = BlockIcon.Of(letters, color);
        Loaded += (_, _) =>
        {
            Model.ModelChanged -= ModelChanged;
            Model.ModelChanged += ModelChanged;
        };
        Unloaded += (_, _) => Model.ModelChanged -= ModelChanged;
    }

    private protected ModelService Model => Context.Services.GetService<ModelService>();

    private protected ReparoBlock Block => (ReparoBlock)ModelItem.GetCurrentValue();

    protected override void OnModelItemChanged(object newItem)
    {
        base.OnModelItemChanged(newItem);
        hints.Clear();
        var parts = new StackPanel { Children = { badges } };
        foreach (var part in Parts())
        {
            parts.Children.Add(part);
        }

        Content = parts;
        Refresh();
    }

    private protected virtual void Refresh()
    {
        badges.Children.Clear();
        foreach (var badge in Badges())
        {
            badges.Children.Add(badge);
        }

        foreach (var (hint, blocks) in hints)
        {
            hint.Visibility = blocks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private protected virtual IEnumerable<Badge> Badges() => Array.Empty<Badge>();

    private protected Badge Setting(string text) => new(text, color);

    private protected static IEnumerable<Badge> RecoverableBadge(InArgument<bool>? recoverable)
    {
        var written = LiveUiPathActivity.WrittenIn(recoverable?.Expression) ?? bool.FalseString;
        if (!bool.TryParse(written, out var always))
        {
            yield return new Badge($"Recoverable when {written}", Badge.Attention);
        }
        else if (!always)
        {
            yield return new Badge("Not recoverable", Badge.Attention);
        }
    }

    private protected virtual IEnumerable<UIElement> Parts() => new[] { Row(Block.Arms.Select(arm => Column(arm.Label, ZoneOf(arm)))) };

    private protected static UIElement Row(IEnumerable<UIElement> columns)
    {
        var row = new UniformGrid { Rows = 1 };
        foreach (var column in columns)
        {
            row.Children.Add(column);
        }

        return row;
    }

    private protected static UIElement Column(string label, UIElement zone)
    {
        var column = new StackPanel { Margin = new Thickness(6, 2, 6, 2) };
        if (label.Length > 0)
        {
            column.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2) });
        }

        column.Children.Add(zone);
        return column;
    }

    private protected static UIElement ZoneForOne(ModelItem holder, string property, string hint)
    {
        var zone = new WorkflowItemPresenter { HintText = hint, MinWidth = 160, MinHeight = 36 };
        zone.SetBinding(WorkflowItemPresenter.ItemProperty, new Binding(property) { Source = holder, Mode = BindingMode.TwoWay });
        return zone;
    }

    private void ModelChanged(object? sender, ModelChangedEventArgs change) => Refresh();

    private UIElement ZoneOf(BlockArm arm)
    {
        var blocks = ModelItem.Properties.Single(property => property.Value?.GetCurrentValue() == arm.Body).Collection;
        // WPF takes a drop only on what is painted: on a gap, to put the block there, and on the rest of the list.
        var gap = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(Border)) };
        gap.VisualTree.SetValue(HeightProperty, 12.0);
        gap.VisualTree.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        // WorkflowItemsPresenter refuses a template built in code until it is sealed.
        gap.Seal();
        var list = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(StackPanel)));
        list.VisualTree.SetValue(MinHeightProperty, 36.0);
        list.VisualTree.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
        list.Seal();
        // Studio takes no drop on the presenter's own hint.
        var hint = new TextBlock
        {
            Text = "Drop Reparo blocks here",
            FontStyle = FontStyles.Italic,
            Foreground = SystemColors.GrayTextBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        };
        hints.Add((hint, blocks));
        return new Grid { Children = { new WorkflowItemsPresenter { MinWidth = 160, SpacerTemplate = gap, ItemsPanel = list, Items = blocks }, hint } };
    }
}
