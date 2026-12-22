using System.Activities;
using System.Activities.Presentation.Model;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Reparo.UiPathBridge.Activities;

internal sealed class ReparoSwitchDesigner : BlockDesigner
{
    private const string Hint = "Drop one Reparo block here. A Sequence holds several";

    private readonly ContentControl arms = new() { Focusable = false };
    private readonly TextBox newCase = new() { MinWidth = 80, Margin = new Thickness(2) };
    private IReadOnlyList<ModelItem>? shown;

    public ReparoSwitchDesigner()
        : base("Sw", BlockIcon.ControlFlow)
    {
    }

    private ModelItemDictionary Cases => ModelItem.Properties[nameof(Cases)].Dictionary;

    private protected override IEnumerable<UIElement> Parts()
    {
        yield return ExpressionBox.Of(ModelItem, nameof(ReparoSwitch<object>.Expression));
        yield return arms;
        var add = new Button { Content = "Add case", Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(2) };
        add.Click += (_, _) => AddCase();
        yield return new StackPanel { Orientation = Orientation.Horizontal, Children = { newCase, add } };
    }

    private protected override void Refresh()
    {
        base.Refresh();
        // Workflow's model gives the body of a case a property to bind to only in this list of its pairs.
        var cases = Cases.Properties["ItemsCollection"].Collection.ToList();
        if (shown is not null && cases.SequenceEqual(shown))
        {
            return;
        }

        shown = cases;
        arms.Content = Row(cases.Select(CaseColumn).Append(Column(Block.Arms[^1].Label, ZoneForOne(ModelItem, nameof(ReparoSwitch<object>.Default), Hint))));
    }

    private UIElement CaseColumn(ModelItem @case)
    {
        var value = @case.Properties["Key"].ComputedValue;
        var remove = new Button { Content = "Remove", HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(2) };
        remove.Click += (_, _) => Cases.Remove(value);
        return new StackPanel { Children = { Column(BlockArm.LabelOfCase(value), ZoneForOne(@case, "Value", Hint)), remove } };
    }

    private void AddCase()
    {
        var type = ModelItem.ItemType.GetGenericArguments().Single();
        var converter = TypeDescriptor.GetConverter(type);
        if (!converter.IsValid(newCase.Text))
        {
            Refuse($"Not a value of type {type.Name}");
            return;
        }

        var value = converter.ConvertFromInvariantString(newCase.Text)!;
        if (Cases.ContainsKey(value))
        {
            Refuse("The Switch has this case already");
            return;
        }

        Cases.Add(value, null);
        newCase.Clear();
        newCase.ClearValue(BorderBrushProperty);
        newCase.ClearValue(ToolTipProperty);
    }

    private void Refuse(string why)
    {
        newCase.BorderBrush = Brushes.Firebrick;
        newCase.ToolTip = why;
    }
}
