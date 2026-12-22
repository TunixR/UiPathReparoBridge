namespace Reparo.UiPathBridge.Activities.Tests;

// They share one WPF thread, and beside the tests that time a run they would take the processor from them.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class InStudio
{
    public const string Name = "In Studio";
}
