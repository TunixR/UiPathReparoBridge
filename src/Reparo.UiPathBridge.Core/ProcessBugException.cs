namespace Reparo.UiPathBridge.Core;

public sealed class ProcessBugException : Exception
{
    // UiPath shows the author the message. Whoever checks it reads the reason: reading a message is banned, as another type's may hold a secret.
    public ProcessBugException(string reason)
        : base(reason)
    {
        Reason = reason;
    }

    public string Reason { get; }
}
