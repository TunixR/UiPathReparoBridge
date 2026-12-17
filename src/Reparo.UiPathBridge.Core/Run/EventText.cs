using System.Diagnostics.CodeAnalysis;

namespace Reparo.UiPathBridge.Core;

/// <summary>A text an Event typed, read or showed, as Reparo may read it: *** when the Event is secret.</summary>
internal sealed record EventText
{
    private EventText(string text) => Text = text;

    public string Text { get; }

    // An Event the Process definition misses, such as one in a UiPath Switch, may be secret without anyone knowing.
    [return: NotNullIfNotNull(nameof(text))]
    public static EventText? Of(BlockDefinition? performed, string? text) =>
        text is null ? null : new(performed is { Secret: false } ? text : UiPathActivities.Masked);
}
