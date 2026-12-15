using System.Activities;
using System.ComponentModel;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

internal sealed class ProcessVariables
{
    // From Reparo Process's own scope. Another block would see a UiPath variable of the same name declared nearer to it.
    private readonly WorkflowDataContext values;
    private readonly IReadOnlyList<(PropertyDescriptor Descriptor, bool Writable)> variables;

    public ProcessVariables(NativeActivityContext context, IEnumerable<Variable> declared)
    {
        values = context.DataContext;
        var visible = values.GetProperties();
        variables = declared.Select(variable => (visible[variable.Name]!, !variable.Modifiers.HasFlag(VariableModifiers.ReadOnly))).ToList();
    }

    public VariableState[] Read() =>
        variables.Select(variable => new VariableState(variable.Descriptor.Name, variable.Descriptor.PropertyType, variable.Descriptor.GetValue(values))).ToArray();

    public bool Holds(string name) => variables.Any(variable => variable.Descriptor.Name == name);

    public object? Read(string name) => Named(name).GetValue(values);

    public void Write(string name, object? value) => Named(name).SetValue(values, value);

    public void Write(IReadOnlyDictionary<string, object?> resumed)
    {
        foreach (var (variable, _) in variables.Where(variable => variable.Writable))
        {
            variable.SetValue(values, resumed[variable.Name]);
        }
    }

    private PropertyDescriptor Named(string name) => variables.First(variable => variable.Descriptor.Name == name).Descriptor;
}
