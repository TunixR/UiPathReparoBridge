using System.Activities;
using System.Activities.Presentation.Converters;
using System.Activities.Presentation.Model;
using System.Activities.Presentation.View;
using System.Windows;
using System.Windows.Data;

namespace Reparo.UiPathBridge.Activities;

internal static class ExpressionBox
{
    public static ExpressionTextBox Of(ModelItem block, string property)
    {
        var type = block.Properties[property].PropertyType;
        var box = new ExpressionTextBox
        {
            OwnerActivity = block,
            ExpressionType = type.GetGenericArguments().Single(),
            HintText = property,
            MaxLines = 1,
            MinWidth = 120,
            Margin = new Thickness(2),
        };
        var binding = new Binding(property) { Source = block, Mode = BindingMode.TwoWay };
        if (typeof(Argument).IsAssignableFrom(type))
        {
            binding.Converter = new ArgumentToExpressionConverter();
            binding.ConverterParameter = nameof(ArgumentDirection.In);
        }

        box.SetBinding(ExpressionTextBox.ExpressionProperty, binding);
        return box;
    }
}
