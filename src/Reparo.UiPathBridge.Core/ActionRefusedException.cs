namespace Reparo.UiPathBridge.Core;

/// <summary>A Modality can't perform the action; its <see cref="Reason"/> goes into the reply's <c>error</c>.</summary>
public sealed class ActionRefusedException : Exception
{
    public ActionRefusedException(string reason)
    {
        Reason = reason;
    }

    public string Reason { get; }
}
