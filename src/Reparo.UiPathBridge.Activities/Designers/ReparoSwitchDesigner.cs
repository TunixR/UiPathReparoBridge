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
        : base(new BlockIcon(BlockIcon.ControlFlow)
            .Fill("M4,4 L8,8 L4,12 L0,8 Z")
            .Line("M7,8 H13 M13,2 H11 A2,2 0 0 0 9,4 V12 A2,2 0 0 0 11,14 H13")
            .Fill("M12.5,0 H14.5 A0.5,0.5 0 0 1 15,0.5 V3.5 A0.5,0.5 0 0 1 14.5,4 H12.5 A0.5,0.5 0 0 1 12,3.5 V0.5 A0.5,0.5 0 0 1 12.5,0 Z M12.5,6 H14.5 A0.5,0.5 0 0 1 15,6.5 V9.5 A0.5,0.5 0 0 1 14.5,10 H12.5 A0.5,0.5 0 0 1 12,9.5 V6.5 A0.5,0.5 0 0 1 12.5,6 Z M12.5,12 H14.5 A0.5,0.5 0 0 1 15,12.5 V15.5 A0.5,0.5 0 0 1 14.5,16 H12.5 A0.5,0.5 0 0 1 12,15.5 V12.5 A0.5,0.5 0 0 1 12.5,12 Z"))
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
