using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

internal static class FailureTypes
{
    private const string Modern = "UiPath.UIAutomationNext.Exceptions.";
    private const string BusinessRule = "UiPath.Core.BusinessRuleException";

    private static readonly Failure ProcessBug = new(FailureKind.ProcessBug);
    private static readonly Failure Infrastructure = new(FailureKind.InfrastructureFailure);

    private static readonly Dictionary<string, Failure> Rows = new()
    {
        { Modern + "NodeNotFoundException", Ui(ErrorCode.UiElementTimeout) },
        { Modern + "RuntimeTimeoutException", Ui(ErrorCode.UiElementTimeout) },
        { Modern + "RuntimeFindException", Ui(ErrorCode.UiElementTimeout) },
        { Modern + "ApplicationNotFoundException", Ui(ErrorCode.UiElementTimeout) },
        { Modern + "WrongTargetApplicationException", Ui(ErrorCode.UiElementTimeout) },
        { Modern + "NodeAmbiguousException", Ui(ErrorCode.UiElementAmbiguous) },
        { Modern + "VerifyActivityExecutionException", Ui(ErrorCode.ExpectationNotMet) },
        { Modern + "InvalidSelectorException", ProcessBug },
        { Modern + "InvalidTargetAttachModeException", ProcessBug },
        { Modern + "InvalidRuntimeBrowserTypeException", ProcessBug },
        { Modern + "InputModeNotSupportedException", ProcessBug },
        { Modern + "PropertyNotSupportedException", ProcessBug },
        { Modern + "RestrictedToWebException", ProcessBug },
        { Modern + "BrowserInvalidURLException", ProcessBug },
        { Modern + "InvalidInUiElementException", ProcessBug },
        { Modern + "CannotFindWebDriverExecutableException", Infrastructure },
        { Modern + "BrowserRequiresNewerWebDriverExecutableException", Infrastructure },
        { Modern + "WebDriverZipIncorrectException", Infrastructure },
        { Modern + "BrowserNotFoundException", Infrastructure },
        { Modern + "NotConnectedException", Infrastructure },
        { Modern + "UIAutomationExeAssistantException", Infrastructure },
        { Modern + "UIAutomationExeLockedException", Infrastructure },
        { Modern + "UIAutomationExeNotRunningException", Infrastructure },
        { Modern + "OrchestratorNotConnectedException", Infrastructure },
        { Modern + "OrchestratorNotFoundException", Infrastructure },
        { Modern + "OrchestratorUnauthorizedException", Infrastructure },
        { Modern + "OrchestratorNoPersonalWorkspaceException", Infrastructure },
        { Modern + "HttpServiceException", Infrastructure },
        { "UiPath.Semantic.Activities.Exceptions.HttpRequestTimeoutException", Infrastructure },
        { "UiPath.Core.FindElementException", Ui(ErrorCode.UiElementTimeout) },
        { "UiPath.Core.InvalidWindowException", Ui(ErrorCode.UiElementTimeout) },
        { "UiPath.Core.InvalidSelectorException", ProcessBug },
        { "UiPath.Core.InvalidFilterSelectorException", ProcessBug },
        { "UiPath.Core.BrowserOperationException", Infrastructure },
        { "UiPath.Core.Activities.FileSystemException", Infrastructure },
        { "UiPath.Core.Activities.OrchestratorHttpException", Infrastructure },
        { "System.IO.IOException", Infrastructure },
        { "System.Net.Http.HttpRequestException", Infrastructure },
        { "System.Net.WebException", Infrastructure },
        { "System.Net.Sockets.SocketException", Infrastructure },
    };

    // Every other Modern or Classic UI exception: they decide only when no type in the chain has a row of its own,
    // so a UI exception that wraps a network failure is an Infrastructure failure.
    private static readonly Dictionary<string, Failure> CatchAlls = new()
    {
        { Modern + "UiAutomationException", Ui(ErrorCode.UiActionFailed) },
        { "UiPath.Core.CoreAPIException", Ui(ErrorCode.UiActionFailed) },
    };

    // A business exception is not a Failure: the process expects it.
    public static Failure? Of(Exception exception)
    {
        var types = Unwrapped(exception).SelectMany(TypesOf).Select(type => type.FullName!).ToList();
        return types.Contains(BusinessRule) ? null : FirstRow(types, Rows) ?? FirstRow(types, CatchAlls) ?? ProcessBug;
    }

    private static Failure? FirstRow(IEnumerable<string> types, Dictionary<string, Failure> rows) =>
        types.Select(type => rows.GetValueOrDefault(type)).FirstOrDefault(failure => failure is not null);

    private static Failure Ui(ErrorCode code) => new(FailureKind.UiFailure, code);

    private static IEnumerable<Exception> Unwrapped(Exception outermost)
    {
        var waiting = new Queue<Exception>(new[] { outermost });
        while (waiting.TryDequeue(out var exception))
        {
            yield return exception;
            if (exception is AggregateException aggregate)
            {
                foreach (var next in aggregate.InnerExceptions)
                {
                    waiting.Enqueue(next);
                }
            }
            else if (exception.InnerException is { } inner)
            {
                waiting.Enqueue(inner);
            }
        }
    }

    private static IEnumerable<Type> TypesOf(Exception exception)
    {
        for (var type = exception.GetType(); type is not null; type = type.BaseType)
        {
            yield return type;
        }
    }
}
