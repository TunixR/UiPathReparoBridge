using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities.Tests;

public class FailureTypesTests
{
    private const string Modern = "UiPath.UIAutomationNext.Exceptions.UiAutomationException";
    private const string Classic = "UiPath.Core.CoreAPIException";

    public static TheoryData<string, FailureKind, ErrorCode?> Types => new()
    {
        { $"UiPath.UIAutomationNext.Exceptions.NodeNotFoundException < {Modern}", FailureKind.UiFailure, ErrorCode.UiElementTimeout },
        { $"UiPath.UIAutomationNext.Exceptions.RuntimeTimeoutException < {Modern}", FailureKind.UiFailure, ErrorCode.UiElementTimeout },
        { $"UiPath.UIAutomationNext.Exceptions.RuntimeFindException < {Modern}", FailureKind.UiFailure, ErrorCode.UiElementTimeout },
        { $"UiPath.UIAutomationNext.Exceptions.ApplicationNotFoundException < {Modern}", FailureKind.UiFailure, ErrorCode.UiElementTimeout },
        { $"UiPath.UIAutomationNext.Exceptions.WrongTargetApplicationException < {Modern}", FailureKind.UiFailure, ErrorCode.UiElementTimeout },
        { $"UiPath.UIAutomationNext.Exceptions.NodeAmbiguousException < {Modern}", FailureKind.UiFailure, ErrorCode.UiElementAmbiguous },
        { $"UiPath.UIAutomationNext.Exceptions.VerifyActivityExecutionException < {Modern}", FailureKind.UiFailure, ErrorCode.ExpectationNotMet },
        { Modern, FailureKind.UiFailure, ErrorCode.UiActionFailed },
        {
            $"UiPath.UIAutomationNext.Activities.Services.RuntimeAnalyze.PopupDetectedException < UiPath.UIAutomationNext.Activities.Services.RuntimeAnalyze.BaseRuntimeException < {Modern}",
            FailureKind.UiFailure, ErrorCode.UiActionFailed
        },
        { $"UiPath.UIAutomationNext.Exceptions.InvalidSelectorException < {Modern}", FailureKind.ProcessBug, null },
        { $"UiPath.UIAutomationNext.Exceptions.InvalidTargetAttachModeException < {Modern}", FailureKind.ProcessBug, null },
        { $"UiPath.UIAutomationNext.Exceptions.InvalidRuntimeBrowserTypeException < {Modern}", FailureKind.ProcessBug, null },
        { $"UiPath.UIAutomationNext.Exceptions.InputModeNotSupportedException < {Modern}", FailureKind.ProcessBug, null },
        { $"UiPath.UIAutomationNext.Exceptions.PropertyNotSupportedException < {Modern}", FailureKind.ProcessBug, null },
        { $"UiPath.UIAutomationNext.Exceptions.RestrictedToWebException < {Modern}", FailureKind.ProcessBug, null },
        { $"UiPath.UIAutomationNext.Exceptions.BrowserInvalidURLException < {Modern}", FailureKind.ProcessBug, null },
        { $"UiPath.UIAutomationNext.Exceptions.InvalidInUiElementException < {Modern}", FailureKind.ProcessBug, null },
        { $"UiPath.UIAutomationNext.Exceptions.CannotFindWebDriverExecutableException < {Modern}", FailureKind.InfrastructureFailure, null },
        { $"UiPath.UIAutomationNext.Exceptions.BrowserRequiresNewerWebDriverExecutableException < {Modern}", FailureKind.InfrastructureFailure, null },
        { $"UiPath.UIAutomationNext.Exceptions.WebDriverZipIncorrectException < {Modern}", FailureKind.InfrastructureFailure, null },
        { $"UiPath.UIAutomationNext.Exceptions.BrowserNotFoundException < {Modern}", FailureKind.InfrastructureFailure, null },
        { $"UiPath.UIAutomationNext.Exceptions.NotConnectedException < {Modern}", FailureKind.InfrastructureFailure, null },
        { $"UiPath.UIAutomationNext.Exceptions.UIAutomationExeAssistantException < {Modern}", FailureKind.InfrastructureFailure, null },
        { $"UiPath.UIAutomationNext.Exceptions.UIAutomationExeLockedException < {Modern}", FailureKind.InfrastructureFailure, null },
        { $"UiPath.UIAutomationNext.Exceptions.UIAutomationExeNotRunningException < {Modern}", FailureKind.InfrastructureFailure, null },
        { $"UiPath.UIAutomationNext.Exceptions.OrchestratorNotConnectedException < {Modern}", FailureKind.InfrastructureFailure, null },
        { $"UiPath.UIAutomationNext.Exceptions.OrchestratorNotFoundException < {Modern}", FailureKind.InfrastructureFailure, null },
        { $"UiPath.UIAutomationNext.Exceptions.OrchestratorUnauthorizedException < {Modern}", FailureKind.InfrastructureFailure, null },
        { $"UiPath.UIAutomationNext.Exceptions.OrchestratorNoPersonalWorkspaceException < {Modern}", FailureKind.InfrastructureFailure, null },
        { $"UiPath.UIAutomationNext.Exceptions.HttpServiceException < {Modern}", FailureKind.InfrastructureFailure, null },
        {
            $"UiPath.Semantic.Activities.Exceptions.HttpRequestTimeoutException < UiPath.Semantic.Activities.Exceptions.SemaException < {Modern}",
            FailureKind.InfrastructureFailure, null
        },
        { "UiPath.Semantic.Activities.Exceptions.UnavailableNetworkException < System.Net.Http.HttpRequestException", FailureKind.InfrastructureFailure, null },
        { $"UiPath.Core.SelectorNotFoundException < UiPath.Core.FindElementException < {Classic}", FailureKind.UiFailure, ErrorCode.UiElementTimeout },
        { $"UiPath.Core.FindElementException < {Classic}", FailureKind.UiFailure, ErrorCode.UiElementTimeout },
        { $"UiPath.Core.InvalidWindowException < {Classic}", FailureKind.UiFailure, ErrorCode.UiElementTimeout },
        { Classic, FailureKind.UiFailure, ErrorCode.UiActionFailed },
        { $"UiPath.Core.ElementOperationException < {Classic}", FailureKind.UiFailure, ErrorCode.UiActionFailed },
        { $"UiPath.Core.InvalidSelectorException < {Classic}", FailureKind.ProcessBug, null },
        { $"UiPath.Core.InvalidFilterSelectorException < {Classic}", FailureKind.ProcessBug, null },
        { $"UiPath.Core.BrowserOperationException < {Classic}", FailureKind.InfrastructureFailure, null },
        { "UiPath.Core.Activities.FileSystemException", FailureKind.InfrastructureFailure, null },
        { "UiPath.Core.Activities.OrchestratorHttpException", FailureKind.InfrastructureFailure, null },
        { "System.IO.IOException", FailureKind.InfrastructureFailure, null },
        { "System.IO.DirectoryNotFoundException", FailureKind.InfrastructureFailure, null },
        { "System.Net.Http.HttpRequestException", FailureKind.InfrastructureFailure, null },
        { "System.Net.WebException", FailureKind.InfrastructureFailure, null },
        { "System.Net.Sockets.SocketException", FailureKind.InfrastructureFailure, null },
        { "System.InvalidCastException", FailureKind.ProcessBug, null },
        { "UiPath.Core.Activities.ElementNotSetException", FailureKind.ProcessBug, null },
    };

    [Theory]
    [MemberData(nameof(Types))]
    public void EachTypeHasItsKindAndCode(string type, FailureKind kind, ErrorCode? code)
    {
        Assert.Equal(new Failure(kind, code), FailureTypes.Of(StandIn.Of(type)));
    }

    [Fact]
    public void ABusinessExceptionIsNotAFailure()
    {
        Assert.Null(FailureTypes.Of(StandIn.Of("UiPath.Core.BusinessRuleException")));
    }

    // As the Robot threw them on the Windows machine.
    public static TheoryData<string, string, FailureKind, ErrorCode?> Wrapped => new()
    {
        { "System.AggregateException", "System.IO.DirectoryNotFoundException", FailureKind.InfrastructureFailure, null },
        { "System.InvalidCastException", "System.FormatException", FailureKind.ProcessBug, null },
        { $"UiPath.Core.InvalidSelectorException < {Classic}", "System.Xml.XmlException", FailureKind.ProcessBug, null },
        { $"UiPath.Core.BrowserOperationException < {Classic}", "System.Runtime.InteropServices.COMException", FailureKind.InfrastructureFailure, null },
        { Modern, "System.Runtime.InteropServices.COMException", FailureKind.UiFailure, ErrorCode.UiActionFailed },
    };

    [Theory]
    [MemberData(nameof(Wrapped))]
    public void AWrappedFailureAsTheRobotThrewItHasItsKindAndCode(string outer, string inner, FailureKind kind, ErrorCode? code)
    {
        Assert.Equal(new Failure(kind, code), FailureTypes.Of(StandIn.Of(outer, StandIn.Of(inner))));
    }

    public static TheoryData<Exception, FailureKind, ErrorCode?> Chains => new()
    {
        { StandIn.Of("System.InvalidCastException", StandIn.Of($"UiPath.UIAutomationNext.Exceptions.NodeNotFoundException < {Modern}")), FailureKind.UiFailure, ErrorCode.UiElementTimeout },
        { StandIn.Of($"UiPath.UIAutomationNext.Exceptions.NodeNotFoundException < {Modern}", StandIn.Of("System.IO.IOException")), FailureKind.UiFailure, ErrorCode.UiElementTimeout },
        { StandIn.Of("System.InvalidCastException", StandIn.Of("System.FormatException", StandIn.Of("System.IO.IOException"))), FailureKind.InfrastructureFailure, null },
        {
            new AggregateException(StandIn.Of($"UiPath.UIAutomationNext.Exceptions.InvalidSelectorException < {Modern}"), StandIn.Of($"UiPath.UIAutomationNext.Exceptions.NodeNotFoundException < {Modern}")),
            FailureKind.ProcessBug, null
        },
        { StandIn.Of(Modern, StandIn.Of("System.Net.Http.HttpRequestException")), FailureKind.InfrastructureFailure, null },
        { StandIn.Of(Classic, StandIn.Of("System.IO.IOException")), FailureKind.InfrastructureFailure, null },
    };

    [Theory]
    [MemberData(nameof(Chains))]
    public void TheOutermostTypeWithARowWinsAndACatchAllOnlyWhenNoneHasOne(Exception exception, FailureKind kind, ErrorCode? code)
    {
        Assert.Equal(new Failure(kind, code), FailureTypes.Of(exception));
    }
}
