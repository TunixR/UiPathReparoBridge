namespace Reparo.UiPathBridge.Core;

public sealed record ActionInput
{
    private ActionInput(string name, object schema)
    {
        Name = name;
        Schema = schema;
    }

    public string Name { get; }

    public object Schema { get; }

    /// <summary>A pixel of the last Observation's image, which arrives as whole numbers <c>x</c> and <c>y</c>.</summary>
    public static ActionInput Point(string name, string description) => new(name, new { type = "object", format = "point", description });

    public static ActionInput Text(string name, string description) => new(name, new { type = "string", description });

    public static ActionInput OneOf(string name, string description, params string[] choices) => new(name, new { type = "string", @enum = choices, description });
}
