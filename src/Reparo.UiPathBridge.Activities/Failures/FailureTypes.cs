using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

internal static class FailureTypes
{
    private const string Modern = "UiPath.UIAutomationNext.Exceptions.";
    private const string EscapedFrom = "Reparo.EscapedFrom";

    // It ships with the Executor, not in UiPath.Activities.Api.
    private const string ChildWorkflowException = "UiPath.Activities.Contracts.ChildWorkflowException";
    private const string BusinessRule = "UiPath.Core.BusinessRuleException";

    private static readonly Row ProcessBug = new(FailureKind.ProcessBug);
    private static readonly Row Infrastructure = new(FailureKind.InfrastructureFailure);

    private static readonly Dictionary<string, Row> Rows = new()
    {
        { Modern + "NodeNotFoundException", Ui(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found") },
        { Modern + "RuntimeTimeoutException", Ui(ErrorCode.UiElementTimeout, "The UI action in this Event timed out") },
        { Modern + "RuntimeFindException", Ui(ErrorCode.UiElementTimeout, "The UI element this Event acts on could not be found") },
        { Modern + "ApplicationNotFoundException", Ui(ErrorCode.UiElementTimeout, "The application this Event acts on was not found") },
        { Modern + "WrongTargetApplicationException", Ui(ErrorCode.UiElementTimeout, "The window this Event found belongs to another application than the one it expects") },
        { Modern + "NodeAmbiguousException", Ui(ErrorCode.UiElementAmbiguous, "More than one UI element matches the one this Event acts on") },
        { Modern + "VerifyActivityExecutionException", Ui(ErrorCode.ExpectationNotMet, "The check after this Event's UI action found the UI in another state than it expects") },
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
        { "UiPath.Core.FindElementException", Ui(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found") },
        // A FindElementException, but an Isolated invoke may keep only the name of its type.
        { "UiPath.Core.SelectorNotFoundException", Ui(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found") },
        { "UiPath.Core.InvalidWindowException", Ui(ErrorCode.UiElementTimeout, "The window this Event acts on was not found or is no longer open") },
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
    private static readonly Dictionary<string, Row> CatchAlls = new()
    {
        { Modern + "UiAutomationException", Ui(ErrorCode.UiActionFailed, "A UI action in this Event failed") },
        { "UiPath.Core.CoreAPIException", Ui(ErrorCode.UiActionFailed, "A UI action in this Event failed") },
    };

    // A business exception is not a Failure: the process expects it.
    public static Failure? Of(Exception exception)
    {
        var chain = Unwrapped(exception).ToList();
        if (chain.SelectMany(TypeNamesOf).Contains(BusinessRule))
        {
            return null;
        }

        return (FirstRow(chain, Rows) ?? FirstRow(chain, CatchAlls) ?? ProcessBug.For(exception.GetType().Name)) with
        {
            EscapedFrom = chain.Select(thrown => thrown.Data[EscapedFrom] as string).FirstOrDefault(file => file is not null),
            CrossedIsolated = chain.Any(thrown => TypeInItsProcess(thrown) is not null),
        };
    }

    /// <summary>Tells a run that invoked <paramref name="file"/> that the file's own run had the failure.</summary>
    public static void MarkEscaped(Exception exception, string file) => exception.Data[EscapedFrom] = file;

    private static Failure? FirstRow(IEnumerable<Exception> chain, Dictionary<string, Row> rows) =>
        chain
            .SelectMany(thrown => TypeNamesOf(thrown).Select(type => rows.GetValueOrDefault(type)?.For(ShortName(TypeNamesOf(thrown).First()))))
            .FirstOrDefault(failure => failure is not null);

    private static string ShortName(string type) => type[(type.LastIndexOf('.') + 1)..];

    private static Row Ui(ErrorCode code, string sentence) => new(FailureKind.UiFailure, code, sentence);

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

    private static IEnumerable<string> TypeNamesOf(Exception exception)
    {
        if (TypeInItsProcess(exception) is { } original)
        {
            yield return original;
        }

        for (var type = exception.GetType(); type is not null; type = type.BaseType)
        {
            yield return type.FullName!;
        }
    }

    private static string? TypeInItsProcess(Exception exception) =>
        exception.GetType() is { FullName: ChildWorkflowException } type ? type.GetProperty("Type")?.GetValue(exception) as string : null;

    // A UI failure's sentence says what failed, and the type's name says how UiPath saw it: neither holds what the
    // Event typed or read.
    private sealed record Row(FailureKind Kind, ErrorCode? Code = null, string? Sentence = null)
    {
        public Failure For(string type) => Code is { } code ? new(Kind, new UiError(code, $"{Sentence} ({type}).")) : new(Kind);
    }
}
