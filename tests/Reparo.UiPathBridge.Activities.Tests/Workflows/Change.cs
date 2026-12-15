using System.Activities;

namespace Reparo.UiPathBridge.Activities.Tests;

internal sealed class Change<T> : CodeActivity
{
    private readonly Func<T, T> change;

    public Change(Variable<T> variable, Func<T, T> change)
    {
        Value = new(variable);
        this.change = change;
    }

    public InOutArgument<T> Value { get; }

    protected override void CacheMetadata(CodeActivityMetadata metadata)
    {
        var value = new RuntimeArgument(nameof(Value), typeof(T), ArgumentDirection.InOut, isRequired: true);
        metadata.Bind(Value, value);
        metadata.AddArgument(value);
    }

    protected override void Execute(CodeActivityContext context) => Value.Set(context, change(Value.Get(context)));
}
