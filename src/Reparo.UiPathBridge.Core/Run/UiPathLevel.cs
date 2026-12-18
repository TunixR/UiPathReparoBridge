using System.Diagnostics;

namespace Reparo.UiPathBridge.Core;

internal static class UiPathLevel
{
    /// <summary>
    /// The UiPath Robot logs Verbose at its Trace level, below Information. UiPath's own Verbose level only adds its
    /// tracing of each activity, which the Bridge never writes.
    /// </summary>
    public const TraceEventType Trace = TraceEventType.Verbose;
}
