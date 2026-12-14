using System.Text.Json;

namespace Reparo.UiPathBridge.Core;

internal sealed class VariablesSnapshot
{
    private readonly List<(VariableState Start, CarriedVariable? Carried)> variables;

    public VariablesSnapshot(IEnumerable<VariableState> variables) =>
        this.variables = variables.Select(variable => (variable, VariablesCodec.Carry(variable))).ToList();

    public IReadOnlyDictionary<string, JsonElement> Sent =>
        variables.Where(variable => variable.Carried is not null).ToDictionary(variable => variable.Start.Name, variable => variable.Carried!.Json);

    public IEnumerable<VariableState> KeptLive => variables.Where(variable => variable.Carried is null).Select(variable => variable.Start);

    /// <summary>The start values with what Reparo returned over them, or why that can't be.</summary>
    public (IReadOnlyDictionary<string, object?>? Values, string? Rejection) ResumeWith(IReadOnlyDictionary<string, JsonElement> returned)
    {
        var values = new Dictionary<string, object?>();
        foreach (var (start, carried) in variables)
        {
            try
            {
                values[start.Name] = carried is null ? start.Value : VariablesCodec.Read(carried, returned.GetValueOrDefault(start.Name, carried.Json));
            }
            catch (Exception)
            {
                return (null, $"the value of Variable '{start.Name}' doesn't convert to {start.Type}");
            }
        }

        return (values, null);
    }
}
