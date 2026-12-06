namespace Reparo.UiPathBridge.Core.Vision;

internal sealed class ActionRefusedException : Exception
{
    public ActionRefusedException(string reason)
    {
        Reason = reason;
    }

    public string Reason { get; }
}
