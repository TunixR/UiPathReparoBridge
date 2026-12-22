using Reparo.UiPathBridge.Core;
using UiPath.Activities.Contracts;

namespace Reparo.UiPathBridge.Activities.Tests;

public class FailureTypesTests
{
    private const string Modern = "UiPath.UIAutomationNext.Exceptions.UiAutomationException";
    private const string Classic = "UiPath.Core.CoreAPIException";
    private const string NodeNotFound = $"UiPath.UIAutomationNext.Exceptions.NodeNotFoundException < {Modern}";

    private static readonly Failure ProcessBug = new(FailureKind.ProcessBug);
    private static readonly Failure Infrastructure = new(FailureKind.InfrastructureFailure);

    public static TheoryData<string, Failure> Types => new()
    {
        { $"UiPath.UIAutomationNext.Exceptions.NodeNotFoundException < {Modern}", Ui(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found (NodeNotFoundException).") },
        { $"UiPath.UIAutomationNext.Exceptions.RuntimeTimeoutException < {Modern}", Ui(ErrorCode.UiElementTimeout, "The UI action in this Event timed out (RuntimeTimeoutException).") },
        { $"UiPath.UIAutomationNext.Exceptions.RuntimeFindException < {Modern}", Ui(ErrorCode.UiElementTimeout, "The UI element this Event acts on could not be found (RuntimeFindException).") },
        { $"UiPath.UIAutomationNext.Exceptions.ApplicationNotFoundException < {Modern}", Ui(ErrorCode.UiElementTimeout, "The application this Event acts on was not found (ApplicationNotFoundException).") },
        { $"UiPath.UIAutomationNext.Exceptions.WrongTargetApplicationException < {Modern}", Ui(ErrorCode.UiElementTimeout, "The window this Event found belongs to another application than the one it expects (WrongTargetApplicationException).") },
        { $"UiPath.UIAutomationNext.Exceptions.NodeAmbiguousException < {Modern}", Ui(ErrorCode.UiElementAmbiguous, "More than one UI element matches the one this Event acts on (NodeAmbiguousException).") },
        { $"UiPath.UIAutomationNext.Exceptions.VerifyActivityExecutionException < {Modern}", Ui(ErrorCode.ExpectationNotMet, "The check after this Event's UI action found the UI in another state than it expects (VerifyActivityExecutionException).") },
        { Modern, Ui(ErrorCode.UiActionFailed, "A UI action in this Event failed (UiAutomationException).") },
        {
            $"UiPath.UIAutomationNext.Activities.Services.RuntimeAnalyze.PopupDetectedException < UiPath.UIAutomationNext.Activities.Services.RuntimeAnalyze.BaseRuntimeException < {Modern}",
            Ui(ErrorCode.UiActionFailed, "A UI action in this Event failed (PopupDetectedException).")
        },
        { $"UiPath.UIAutomationNext.Exceptions.InvalidSelectorException < {Modern}", ProcessBug },
        { $"UiPath.UIAutomationNext.Exceptions.InvalidTargetAttachModeException < {Modern}", ProcessBug },
        { $"UiPath.UIAutomationNext.Exceptions.InvalidRuntimeBrowserTypeException < {Modern}", ProcessBug },
        { $"UiPath.UIAutomationNext.Exceptions.InputModeNotSupportedException < {Modern}", ProcessBug },
        { $"UiPath.UIAutomationNext.Exceptions.PropertyNotSupportedException < {Modern}", ProcessBug },
        { $"UiPath.UIAutomationNext.Exceptions.RestrictedToWebException < {Modern}", ProcessBug },
        { $"UiPath.UIAutomationNext.Exceptions.BrowserInvalidURLException < {Modern}", ProcessBug },
        { $"UiPath.UIAutomationNext.Exceptions.InvalidInUiElementException < {Modern}", ProcessBug },
        { $"UiPath.UIAutomationNext.Exceptions.CannotFindWebDriverExecutableException < {Modern}", Infrastructure },
        { $"UiPath.UIAutomationNext.Exceptions.BrowserRequiresNewerWebDriverExecutableException < {Modern}", Infrastructure },
        { $"UiPath.UIAutomationNext.Exceptions.WebDriverZipIncorrectException < {Modern}", Infrastructure },
        { $"UiPath.UIAutomationNext.Exceptions.BrowserNotFoundException < {Modern}", Infrastructure },
        { $"UiPath.UIAutomationNext.Exceptions.NotConnectedException < {Modern}", Infrastructure },
        { $"UiPath.UIAutomationNext.Exceptions.UIAutomationExeAssistantException < {Modern}", Infrastructure },
        { $"UiPath.UIAutomationNext.Exceptions.UIAutomationExeLockedException < {Modern}", Infrastructure },
        { $"UiPath.UIAutomationNext.Exceptions.UIAutomationExeNotRunningException < {Modern}", Infrastructure },
        { $"UiPath.UIAutomationNext.Exceptions.OrchestratorNotConnectedException < {Modern}", Infrastructure },
        { $"UiPath.UIAutomationNext.Exceptions.OrchestratorNotFoundException < {Modern}", Infrastructure },
        { $"UiPath.UIAutomationNext.Exceptions.OrchestratorUnauthorizedException < {Modern}", Infrastructure },
        { $"UiPath.UIAutomationNext.Exceptions.OrchestratorNoPersonalWorkspaceException < {Modern}", Infrastructure },
        { $"UiPath.UIAutomationNext.Exceptions.HttpServiceException < {Modern}", Infrastructure },
        {
            $"UiPath.Semantic.Activities.Exceptions.HttpRequestTimeoutException < UiPath.Semantic.Activities.Exceptions.SemaException < {Modern}",
            Infrastructure
        },
        { "UiPath.Semantic.Activities.Exceptions.UnavailableNetworkException < System.Net.Http.HttpRequestException", Infrastructure },
        { $"UiPath.Core.SelectorNotFoundException < UiPath.Core.FindElementException < {Classic}", Ui(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found (SelectorNotFoundException).") },
        { $"UiPath.Core.FindElementException < {Classic}", Ui(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found (FindElementException).") },
        { $"UiPath.Core.InvalidWindowException < {Classic}", Ui(ErrorCode.UiElementTimeout, "The window this Event acts on was not found or is no longer open (InvalidWindowException).") },
        { Classic, Ui(ErrorCode.UiActionFailed, "A UI action in this Event failed (CoreAPIException).") },
        { $"UiPath.Core.ElementOperationException < {Classic}", Ui(ErrorCode.UiActionFailed, "A UI action in this Event failed (ElementOperationException).") },
        { $"UiPath.Core.InvalidSelectorException < {Classic}", ProcessBug },
        { $"UiPath.Core.InvalidFilterSelectorException < {Classic}", ProcessBug },
        { $"UiPath.Core.BrowserOperationException < {Classic}", Infrastructure },
        { "UiPath.Core.Activities.FileSystemException", Infrastructure },
        { "UiPath.Core.Activities.OrchestratorHttpException", Infrastructure },
        { "System.IO.IOException", Infrastructure },
        { "System.IO.DirectoryNotFoundException", Infrastructure },
        { "System.Net.Http.HttpRequestException", Infrastructure },
        { "System.Net.WebException", Infrastructure },
        { "System.Net.Sockets.SocketException", Infrastructure },
        { "System.InvalidCastException", ProcessBug },
        { "UiPath.Core.Activities.ElementNotSetException", ProcessBug },
    };

    [Theory]
    [MemberData(nameof(Types))]
    public void EachTypeHasItsKindCodeAndDescription(string type, Failure failure)
    {
        Assert.Equal(failure, FailureTypes.Of(StandIn.Of(type)));
    }

    [Fact]
    public void TheDescriptionNeverHoldsUiPathsMessage()
    {
        var thrown = StandIn.Of(NodeNotFound, new IOException(), "Could not find <wnd app='bank.exe' /><ctrl name='Card 4111 1111 1111 1111' />");

        Assert.Equal("The UI element this Event acts on was not found (NodeNotFoundException).", FailureTypes.Of(thrown)!.Error!.Description);
    }

    [Fact]
    public void ABusinessExceptionIsNotAFailure()
    {
        Assert.Null(FailureTypes.Of(StandIn.Of("UiPath.Core.BusinessRuleException")));
    }

    // As the Robot threw them on the Windows machine.
    public static TheoryData<string, string, Failure> Wrapped => new()
    {
        { "System.AggregateException", "System.IO.DirectoryNotFoundException", Infrastructure },
        { "System.InvalidCastException", "System.FormatException", ProcessBug },
        { $"UiPath.Core.InvalidSelectorException < {Classic}", "System.Xml.XmlException", ProcessBug },
        { $"UiPath.Core.BrowserOperationException < {Classic}", "System.Runtime.InteropServices.COMException", Infrastructure },
        { Modern, "System.Runtime.InteropServices.COMException", Ui(ErrorCode.UiActionFailed, "A UI action in this Event failed (UiAutomationException).") },
    };

    [Theory]
    [MemberData(nameof(Wrapped))]
    public void AWrappedFailureAsTheRobotThrewItHasItsKindCodeAndDescription(string outer, string inner, Failure failure)
    {
        Assert.Equal(failure, FailureTypes.Of(StandIn.Of(outer, StandIn.Of(inner))));
    }

    public static TheoryData<Exception, Failure> Chains => new()
    {
        { StandIn.Of("System.InvalidCastException", StandIn.Of(NodeNotFound)), Ui(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found (NodeNotFoundException).") },
        { StandIn.Of(NodeNotFound, StandIn.Of("System.IO.IOException")), Ui(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found (NodeNotFoundException).") },
        { StandIn.Of("System.InvalidCastException", StandIn.Of("System.FormatException", StandIn.Of("System.IO.IOException"))), Infrastructure },
        { new AggregateException(StandIn.Of($"UiPath.UIAutomationNext.Exceptions.InvalidSelectorException < {Modern}"), StandIn.Of(NodeNotFound)), ProcessBug },
        { StandIn.Of(Modern, StandIn.Of("System.Net.Http.HttpRequestException")), Infrastructure },
        { StandIn.Of(Classic, StandIn.Of("System.IO.IOException")), Infrastructure },
    };

    [Theory]
    [MemberData(nameof(Chains))]
    public void TheOutermostTypeWithARowWinsAndACatchAllOnlyWhenNoneHasOne(Exception exception, Failure failure)
    {
        Assert.Equal(failure, FailureTypes.Of(exception));
    }

    public static TheoryData<Exception, Failure?> Isolated => new()
    {
        { StandIn.Of(NodeNotFound), Ui(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found (NodeNotFoundException).") },
        { StandIn.Of("System.InvalidCastException", StandIn.Of(NodeNotFound)), Ui(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found (NodeNotFoundException).") },
        { StandIn.Of("UiPath.Core.SelectorNotFoundException"), Ui(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found (SelectorNotFoundException).") },
        { StandIn.Of("System.IO.IOException"), Infrastructure },
        { StandIn.Of("System.InvalidCastException"), ProcessBug },
        { StandIn.Of("UiPath.Core.BusinessRuleException"), null },
    };

    [Theory]
    [MemberData(nameof(Isolated))]
    public void AFailureAnIsolatedInvokeRebuiltHasTheKindCodeAndDescriptionOfItsTypeInTheFilesProcess(Exception original, Failure? failure)
    {
        Assert.Equal(failure is null ? null : failure with { CrossedIsolated = true }, FailureTypes.Of(new ChildWorkflowException(original)));
    }

    [Fact]
    public void AFailureNamesTheFileWhoseRunItEscapedLastHoweverItWasWrapped()
    {
        var thrown = StandIn.Of(NodeNotFound);
        FailureTypes.MarkEscaped(thrown, "EnterPin.xaml");
        FailureTypes.MarkEscaped(thrown, "SignIn.xaml");

        Assert.Equal("SignIn.xaml", FailureTypes.Of(new AggregateException(new InvalidCastException("", thrown)))!.EscapedFrom);
        Assert.Null(FailureTypes.Of(StandIn.Of(NodeNotFound))!.EscapedFrom);
    }

    private static Failure Ui(ErrorCode code, string description) => new(FailureKind.UiFailure, new(code, description));
}
