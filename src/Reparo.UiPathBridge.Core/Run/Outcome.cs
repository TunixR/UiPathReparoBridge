namespace Reparo.UiPathBridge.Core;

internal enum Outcome
{
    Completed,
    Local,
    RecoveryFailed,
    RecoveryUnavailable,
    PayloadRejected,
    RecoveryTimedOut,
    ContinuationRejected,
    ContinuationFailed,
    BusinessException,
    Stopped,
    Killed,
}
