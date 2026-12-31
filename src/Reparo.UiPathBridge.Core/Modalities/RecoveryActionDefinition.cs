namespace Reparo.UiPathBridge.Core;

/// <summary>A Recovery action a Modality offers Reparo. It takes all of its inputs, and no others.</summary>
public sealed record RecoveryActionDefinition(string Name, string Description, params ActionInput[] Inputs)
{
    public object InputSchema => new
    {
        type = "object",
        properties = Inputs.ToDictionary(input => input.Name, input => input.Schema),
        required = Inputs.Select(input => input.Name),
        additionalProperties = false,
    };
}
