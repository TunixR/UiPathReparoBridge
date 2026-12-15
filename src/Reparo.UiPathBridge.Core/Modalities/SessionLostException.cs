namespace Reparo.UiPathBridge.Core;

public sealed class SessionLostException : Exception
{
    public SessionLostException(string reason)
    {
        Reason = reason;
    }

    public string Reason { get; }
}
