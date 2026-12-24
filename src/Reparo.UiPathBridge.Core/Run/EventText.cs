using System.Diagnostics.CodeAnalysis;

namespace Reparo.UiPathBridge.Core;

/// <summary>A text an Event typed, read or showed, as Reparo may read it: *** once its Task is known to be secret.</summary>
internal sealed record EventText
{
    private readonly TaskEvent taskEvent;
    private readonly string text;

    private EventText(TaskEvent taskEvent, string text) => (this.taskEvent, this.text) = (taskEvent, text);

    public string Text => taskEvent.Secret ? UiPathActivities.Masked : text;

    [return: NotNullIfNotNull(nameof(text))]
    public static EventText? Of(TaskEvent taskEvent, string? text) =>
        text is null ? null : new(taskEvent, text);
}
