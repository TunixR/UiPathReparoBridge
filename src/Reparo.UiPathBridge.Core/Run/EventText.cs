using System.Diagnostics.CodeAnalysis;

namespace Reparo.UiPathBridge.Core;

/// <summary>A text an Event typed, read or showed, as Reparo may read it: *** when its Task is secret.</summary>
internal sealed record EventText
{
    private EventText(string text) => Text = text;

    public string Text { get; }

    [return: NotNullIfNotNull(nameof(text))]
    public static EventText? Of(BlockDefinition task, string? text) =>
        text is null ? null : new(task.Secret ? UiPathActivities.Masked : text);
}
