using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core.Tests;

public class RetrofitTests
{
    private const string Header = @"xmlns='http://schemas.microsoft.com/netfx/2009/xaml/activities'
        xmlns:s='clr-namespace:System;assembly=System.Private.CoreLib'
        xmlns:sap2010='http://schemas.microsoft.com/netfx/2010/xaml/activities/presentation'
        xmlns:scg='clr-namespace:System.Collections.Generic;assembly=System.Private.CoreLib'
        xmlns:sd='clr-namespace:System.Data;assembly=System.Data.Common'
        xmlns:ss='clr-namespace:System.Security;assembly=System.Private.CoreLib'
        xmlns:mca='clr-namespace:Microsoft.CSharp.Activities;assembly=System.Activities'
        xmlns:ui='http://schemas.uipath.com/workflow/activities'
        xmlns:uix='http://schemas.uipath.com/workflow/activities/uix'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";

    private static readonly XNamespace Blocks = "clr-namespace:Reparo.UiPathBridge.Activities;assembly=Reparo.UiPathBridge.Activities";
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/netfx/2010/xaml/activities/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XName IdRef = Presentation + "WorkflowViewState.IdRef";

    public static TheoryData<string, string> Wrapped => new()
    {
        {
            Named("Approve", Click("Approve")),
            "Process 'Approve' [Activity 'Approve: steps (retrofit)' [Task 'Approve' [NClick]]]"
        },
        {
            Sequence(Named("Approve the request", Click("Open"), Click("Approve"))),
            "Process 'Main' [Activity 'Approve the request' [Task 'Open' [NClick], Task 'Approve' [NClick]]]"
        },
        {
            Sequence(Named("Approve the request", Log("Start"), Click("Approve"))),
            "Process 'Main' [Activity 'Approve the request' [Task 'Approve the request' [Sequence [LogMessage, NClick]]]]"
        },
        {
            Sequence(Named("Decide", Named("Read the amount", Log("Reading"), Click("Amount")), Named("Fill it in", Click("Reason"), Click("Approve")))),
            "Process 'Main' [Activity 'Decide' [Task 'Read the amount' [Sequence [LogMessage, NClick]], Sequence [Task 'Reason' [NClick], Task 'Approve' [NClick]]]]"
        },
        {
            Sequence(Sequence(Click("Open")), Click("Approve"), Log("Approved"), Log("Done")),
            "Process 'Main' [Activity 'Main: steps (retrofit)' [Task 'Open' [NClick], Task 'Approve' [NClick], Task 'Approved to Done (retrofit)' [Sequence [LogMessage, LogMessage]]]]"
        },
        {
            Sequence(Click("Approve"), Log("Approved")),
            "Process 'Main' [Activity 'Main: steps (retrofit)' [Task 'Approve' [NClick], Task 'Approved' [LogMessage]]]"
        },
        {
            Sequence(Try(Sequence(Click("Approve")), Log("Failed")), Retry(Click("Save"))),
            "Process 'Main' [Activity 'Main: steps (retrofit)' [Task 'Approve' [TryCatch [Sequence [NClick], LogMessage]], Task 'Save' [RetryScope [NClick]]]]"
        },
        {
            Sequence(Card(Click("Open"), Named("Decide", Click("Approve")))),
            "Process 'Main' [NApplicationCard [Sequence [Activity 'Use Spending: steps (retrofit)' [Task 'Open' [NClick]], Activity 'Decide' [Task 'Decide' [NClick]]]]]"
        },
        {
            Sequence(Named("Work", Log("Start"), Card(Click("Open")), Click("Close"))),
            "Process 'Main' [Activity 'Work: steps (retrofit)' [Task 'Start' [LogMessage]], NApplicationCard [Sequence [Activity 'Use Spending: steps (retrofit)' [Task 'Open' [NClick]]]], Activity 'Work: steps (retrofit)' [Task 'Close' [NClick]]]"
        },
        {
            Card(Click("Approve")),
            "Process 'Main' [NApplicationCard [Sequence [Activity 'Use Spending: steps (retrofit)' [Task 'Approve' [NClick]]]]]"
        },
        {
            Sequence(@$"<If DisplayName='Over budget?' Condition='[total &gt; budget]' {Id("If")}><If.Then>{Click("Reject")}</If.Then><If.Else>{Named("Accept", Click("Approve"))}</If.Else></If>"),
            "Process 'Main' [If 'Over budget?' Condition=[total > budget] [Then: Activity 'Over budget?: Then: steps (retrofit)' [Task 'Reject' [NClick]], Else: Activity 'Accept' [Task 'Accept' [NClick]]]]"
        },
        {
            Sequence(Named("Decide", @$"<If DisplayName='Over budget?' Condition='[over]' {Id("If")}><If.Then>{Click("Reject")}</If.Then><If.Else><x:Null /></If.Else></If>")),
            "Process 'Main' [Activity 'Decide' [If 'Over budget?' Condition=[over] [Then: Task 'Reject' [NClick]]]]"
        },
        {
            Sequence(@$"<Switch x:TypeArguments='x:String' DisplayName='Kind' Expression='[kind]' {Id("Switch")}><Switch.Default>{Click("Escalate")}</Switch.Default>{Click("Approve").Replace("<uix:NClick ", "<uix:NClick x:Key='Travel' ", StringComparison.Ordinal)}<Sequence x:Key='Hardware' {Id("Sequence")}>{Named("Tag", Click("Tag"))}{Named("Accept", Click("Accept"))}</Sequence><x:Null x:Key='None' /></Switch>"),
            "Process 'Main' [Switch 'Kind' Expression=[kind] [Cases: Activity Travel 'Kind: Travel: steps (retrofit)' [Task 'Approve' [NClick]], Sequence Hardware [Activity 'Tag' [Task 'Tag' [NClick]], Activity 'Accept' [Task 'Accept' [NClick]]], Null None, Default: Activity 'Kind: Default: steps (retrofit)' [Task 'Escalate' [NClick]]]]"
        },
        {
            Sequence(@$"<While DisplayName='Each page' Condition='[more]' {Id("While")}>{Sequence(Click("Next"))}</While>"),
            "Process 'Main' [While 'Each page' Condition=[more] CheckFirst=True [Activity 'Each page: steps (retrofit)' [Task 'Next' [NClick]]]]"
        },
        {
            Sequence(@$"<ui:InterruptibleDoWhile DisplayName='Each page' {Id("InterruptibleDoWhile")}><ui:InterruptibleDoWhile.Condition><mca:CSharpValue x:TypeArguments='x:Boolean' {Id("CSharpValue")}>more</mca:CSharpValue></ui:InterruptibleDoWhile.Condition><ui:InterruptibleDoWhile.Body>{Click("Next")}</ui:InterruptibleDoWhile.Body></ui:InterruptibleDoWhile>"),
            "Process 'Main' [While 'Each page' CheckFirst=False [Condition: CSharpValue, Activity 'Each page: steps (retrofit)' [Task 'Next' [NClick]]]]"
        },
        {
            Sequence(@$"<While DisplayName='Each page' {Id("While")}><While.Condition><VisualBasicValue x:TypeArguments='x:Boolean' ExpressionText='more' {Id("VisualBasicValue")} /></While.Condition>{Click("Next")}</While>"),
            "Process 'Main' [While 'Each page' CheckFirst=True [Condition: VisualBasicValue, Activity 'Each page: steps (retrofit)' [Task 'Next' [NClick]]]]"
        },
        {
            Sequence(Named("Decide", Click("Open"), Named("Check the budget", @$"<If DisplayName='Over budget?' Condition='[over]' {Id("If")}><If.Then>{Click("Reject")}</If.Then></If>"))),
            "Process 'Main' [Activity 'Decide' [Task 'Open' [NClick], Sequence [If 'Over budget?' Condition=[over] [Then: Task 'Reject' [NClick]]]]]"
        },
        {
            Sequence(@$"<While DisplayName='Each page' Condition='[more]' {Id("While")}>{Sequence(Click("Next"), @$"<If DisplayName='Last?' Condition='[last]' {Id("If")}><If.Then>{Jump("Break")}</If.Then><If.Else>{Jump("Continue")}</If.Else></If>")}</While>"),
            "Process 'Main' [While 'Each page' Condition=[more] CheckFirst=True [Activity 'Each page: steps (retrofit)' [Task 'Next' [NClick]], If 'Last?' Condition=[last] [Then: Break 'Break', Else: Continue 'Continue']]]"
        },
        {
            Sequence(Click("Approve"), Invoke("SignOut.xaml"), Invoke("Sign.xaml"), Invoke("[path]")),
            "Process 'Main' [Activity 'Main: steps (retrofit)' [Task 'Approve' [NClick], Subprocess 'SignOut.xaml' Instrumented=False [InvokeWorkflowFile], Subprocess 'Sign.xaml' Instrumented=True [InvokeWorkflowFile], Subprocess '[path]' Instrumented=False [InvokeWorkflowFile]]]"
        },
        {
            Sequence(Try(Sequence(Log("Start"), Click("Approve")), Click("Menu"), Click("Shortcut"))),
            "Process 'Main' [Activity 'Main: steps (retrofit)' [Task 'Approve' [TryCatch [Sequence [LogMessage, NClick], NClick, NClick]]]]"
        },
        {
            Sequence(Try(Sequence(Click("Approve"), Log("Approved")), Click("Menu"))),
            "Process 'Main' [TryCatch [Sequence [Activity 'Try Catch: steps (retrofit)' Recoverable=False [Task 'Approve' [NClick], Task 'Approved' [LogMessage]]], NClick]]"
        },
        {
            Sequence(Try(Click("Approve"), Sequence(Click("Menu"), Click("Confirm")))),
            "Process 'Main' [TryCatch [Sequence [Activity 'Try Catch: steps (retrofit)' Recoverable=False [Task 'Approve' [NClick]]], Sequence [NClick, NClick]]]"
        },
        {
            Sequence(Try(Retry(Click("Approve")), Click("Menu"))),
            "Process 'Main' [TryCatch [Sequence [Activity 'Try Catch: steps (retrofit)' Recoverable=False [Task 'Approve' [RetryScope [NClick]]]], NClick]]"
        },
        {
            Sequence(Try(Sequence(Click("Open"), Click("Approve")), Click("Close"))),
            "Process 'Main' [TryCatch [Sequence [Activity 'Try Catch: steps (retrofit)' Recoverable=False [Task 'Open' [NClick], Task 'Approve' [NClick]]], NClick]]"
        },
        {
            Sequence(Named("Save", Retry(Card(Click("Save"))))),
            "Process 'Main' [RetryScope [Sequence [NApplicationCard [Sequence [Activity 'Use Spending: steps (retrofit)' Recoverable=False [Task 'Save' [NClick]]]]]]]"
        },
        {
            Sequence(@$"<While DisplayName='Each page' Condition='[more]' {Id("While")}>{Try(Click("Next"), Sequence(Log("Failed"), Jump("Continue")))}</While>"),
            "Process 'Main' [While 'Each page' Condition=[more] CheckFirst=True [TryCatch [Sequence [Activity 'Try Catch: steps (retrofit)' Recoverable=False [Task 'Next' [NClick]]], Sequence [LogMessage, Continue 'Continue']]]]"
        },
        {
            Sequence(Click("Approve"), Parallel(Log("Finance"), Log("Requester"))),
            "Process 'Main' [Activity 'Main: steps (retrofit)' [Task 'Approve' [NClick]], Parallel [LogMessage, LogMessage]]"
        },
        {
            Sequence(@$"<ui:CommentOut {Id("CommentOut")}><ui:CommentOut.Body>{Sequence(Click("Old"))}</ui:CommentOut.Body></ui:CommentOut>", Click("Approve"), Sequence()),
            "Process 'Main' [CommentOut [Sequence [NClick]], Activity 'Main: steps (retrofit)' [Task 'Approve' [NClick], Sequence]]"
        },
    };

    [Theory]
    [MemberData(nameof(Wrapped))]
    public void TheAuthorsActivitiesGoInBlocks(string body, string outline) => Assert.Equal(outline, OutlineOf(BodyOf(Retrofitted(body))));

    [Theory]
    [InlineData("<Flowchart DisplayName='Approve' />", "RP-RET-005")]
    [InlineData("<StateMachine DisplayName='Approve' />", "RP-RET-005")]
    [InlineData("", "RP-RET-001")]
    [InlineData("<Sequence sap2010:WorkflowViewState.IdRef='Sequence_1'><Assign sap2010:WorkflowViewState.IdRef='Assign_1' /></Sequence>", "RP-RET-006")]
    [InlineData("<Sequence xmlns:r='clr-namespace:Reparo.UiPathBridge.Activities;assembly=Reparo.UiPathBridge.Activities'><r:ReparoProcess /></Sequence>", "RP-RET-004")]
    public void AFileTheBlocksCannotHoldIsRefused(string body, string code)
    {
        var (workflow, report) = Of(body);

        Assert.Null(workflow);
        Assert.Equal((code, RetrofitAsk.Refused), Assert.Single(report.Select(line => (line.Code, line.Ask))));
    }

    public static TheoryData<string, string, string> Reported => new()
    {
        { "RP-RET-007", "Notify", Sequence(Click("Approve"), Parallel(Log("Finance"))) },
        { "RP-RET-007", "First to answer", Sequence(Click("Approve"), $"<Pick DisplayName='First to answer' {Id("Pick")}><PickBranch><PickBranch.Trigger>{Log("Finance")}</PickBranch.Trigger></PickBranch></Pick>") },
        { "RP-RET-007", "Notify each", Sequence(Click("Approve"), $"<ui:ParallelForEach x:TypeArguments='x:String' DisplayName='Notify each' {Id("ParallelForEach")}><ui:ParallelForEach.Body><ActivityAction x:TypeArguments='x:String'>{Log("Finance")}</ActivityAction></ui:ParallelForEach.Body></ui:ParallelForEach>") },
        { "RP-RET-007", "Review", Sequence(Click("Approve"), $"<Flowchart DisplayName='Review' {Id("Flowchart")}><FlowStep>{Log("Finance")}</FlowStep></Flowchart>") },
        { "RP-RET-007", "Review", Sequence(Click("Approve"), $"<StateMachine DisplayName='Review' {Id("StateMachine")}><State><State.Entry>{Log("Finance")}</State.Entry></State></StateMachine>") },
        { "RP-RET-007", "Loaded", Sequence(Click("Approve"), @$"<uix:NCheckState DisplayName='Loaded' {Id("NCheckState")}><uix:NCheckState.Target><uix:TargetAnchorable /></uix:NCheckState.Target><uix:NCheckState.IfExists>{Sequence(Log("Yes"))}</uix:NCheckState.IfExists></uix:NCheckState>") },
        { "RP-RET-007", "Each file", Sequence(Click("Approve"), $"<ui:ForEachFileX DisplayName='Each file' {Id("ForEachFileX")} />") },
        { "RP-RET-008", "Use Spending", Sequence(Click("Approve"), Card()) },
        { "RP-RET-009", "Break", Sequence($"<While Condition='[more]' {Id("While")}>{Try(Click("Next"), $"<If {Id("If")}><If.Then>{Jump("Break")}</If.Then></If>")}</While>") },
        { "RP-RET-010", "Try Catch", Sequence(Try(Sequence(Click("Open"), Click("Approve")), Log("Failed"))) },
        { "RP-RET-007", "Each page", Sequence(Click("Approve"), PagesWith("MaxIterations='5'")) },
        { "RP-RET-007", "Each page", Sequence(Click("Approve"), PagesWith("CurrentIndex='[page]'")) },
        { "RP-RET-009", "'Break' is in 'Kind'", Sequence($"<While Condition='[more]' {Id("While")}>{Sequence(Click("Next"), $"<ui:IfElseIfV2 DisplayName='Kind' {Id("IfElseIfV2")}><ui:IfElseIfV2.Then>{Jump("Break")}</ui:IfElseIfV2.Then></ui:IfElseIfV2>")}</While>") },
        { "RP-RET-012", "ColumnNames", Sequence($"<ui:ForEachRow DisplayName='Each row' DataTable='[table]' ColumnNames='[names]' {Id("ForEachRow")}><ui:ForEachRow.Body><ActivityAction x:TypeArguments='sd:DataRow'>{Click("Open")}</ActivityAction></ui:ForEachRow.Body></ui:ForEachRow>") },
        { "RP-RET-026", "'Each row'", Sequence($"<ui:ForEachRow DisplayName='Each row' DataTable='[table]' {Id("ForEachRow")}><ui:ForEachRow.Body><ActivityAction x:TypeArguments='sd:DataRow'>{Click("Open")}</ActivityAction></ui:ForEachRow.Body></ui:ForEachRow>") },
        { "RP-RET-025", "'Each line' in 'index'", Sequence(ForEach("x:String", "line", "[lines]", Click("Open")).Replace("<ui:ForEach ", "<ui:ForEach DisplayName='Each line' CurrentIndex='[index]' ", StringComparison.Ordinal)) },
        { "RP-RET-013", "[path]", Sequence(Click("Approve"), Invoke("[path]")) },
        { "RP-RET-014", "'Type it'", Sequence("<Sequence.Variables><Variable x:TypeArguments='ss:SecureString' Name='pin' /></Sequence.Variables>", Click("Open"), $"<uix:NTypeInto DisplayName='Type it' SecureText='[pin]' {Id("NTypeInto")}><uix:NTypeInto.Target><uix:TargetAnchorable /></uix:NTypeInto.Target></uix:NTypeInto>") },
        { "RP-RET-015", "Approve", Sequence(Click("Approve").Replace("<uix:NClick ", "<uix:NClick ContinueOnError='True' ", StringComparison.Ordinal)) },
        { "RP-RET-016", "1 made-up names", Sequence(Click("Approve")) },
        { "RP-RET-018", "'Read the password'", Sequence(Click("Read the password")) },
        { "RP-RET-020", "1 Activity, 1 Task", Sequence(Click("Approve")) },
        { "RP-RET-021", "Work", Sequence(Named("Work", Card(Click("Approve")))) },
    };

    [Theory]
    [MemberData(nameof(Reported))]
    public void TheReportNamesWhatTheAuthorHasToKnow(string code, string names, string body)
    {
        var line = Assert.Single(Of(body).Report, line => line.Code == code);

        Assert.Contains(names, line.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnArgumentReparoCouldSeeIsReportedToTheAuthor()
    {
        const string Members = "<x:Members><x:Property Name='request' Type='InArgument(x:String)' /><x:Property Name='budget' Type='OutArgument(x:Int32)' /></x:Members>";

        var line = Assert.Single(Of(Members + Sequence(Click("Approve"))).Report, line => line.Code == "RP-RET-019");

        Assert.Contains("argument: request.", line.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AJumpInAUiPathLoopInsideACatchStaysUiPaths()
    {
        var retrofitted = Retrofitted(Sequence(Try(Sequence(Click("Open"), Click("Approve")), $"<While Condition='[more]' {Id("While")}>{Jump("Break")}</While>")));

        Assert.Single(retrofitted.Descendants(), element => element.Name.LocalName == "Break");
        Assert.DoesNotContain(retrofitted.Descendants(), element => element.Name == Blocks + "ReparoBreak");
    }

    [Fact]
    public void ARootVariableMovesOntoTheProcessAsItWas()
    {
        var retrofitted = Retrofitted(Sequence("<Sequence.Variables><Variable x:TypeArguments='x:Int32' Default='[start]' Name='page' /></Sequence.Variables>", Click("Approve")));

        Assert.Equal("page: x:Int32 = [start]", Assert.Single(VariablesOf(retrofitted)));
        Assert.DoesNotContain(retrofitted.Descendants(), element => element.Name.LocalName is "Assign" or "Sequence.Variables");
    }

    [Theory]
    [InlineData("<Variable x:TypeArguments='x:Int32' Name='page' Default='1' />", "page", "1")]
    [InlineData("<Variable x:TypeArguments='x:Int32' Name='page' Default='[first]' Modifiers='ReadOnly' />", "page", "[first]")]
    [InlineData("<Variable x:TypeArguments='x:String' Name='page' Default='' />", "page", "<Literal Value=''>")]
    [InlineData("<Variable x:TypeArguments='x:Int32' Name='page'><Variable.Default><Literal x:TypeArguments='x:Int32' Value='1' /></Variable.Default></Variable>", "page", "<Literal Value='1'>")]
    public void AnInnerVariablesDefaultIsSetWhereItsScopeStarts(string variable, string name, string value)
    {
        var retrofitted = Retrofitted(Sequence(Named("Search", $"<Sequence.Variables>{variable}</Sequence.Variables>", Click("Next"))));

        Assert.StartsWith($"{name}: x:", Assert.Single(VariablesOf(retrofitted)), StringComparison.Ordinal);
        Assert.DoesNotContain("=", Assert.Single(VariablesOf(retrofitted)), StringComparison.Ordinal);
        Assert.Equal($"[{name}] = {value}", Assert.Single(AssignsOf(retrofitted)));
        Assert.Equal(
            "Process 'Main' [Activity 'Search' [Task 'Search' [Sequence [Assign, NClick]]]]",
            OutlineOf(BodyOf(retrofitted)));
    }

    [Fact]
    public void AVariableInALoopIsResetAtEachPass()
    {
        var retrofitted = Retrofitted(Sequence($"<While Condition='[more]' {Id("While")}>{Sequence("<Sequence.Variables><Variable x:TypeArguments='x:String' Name='text' /></Sequence.Variables>", Click("Next"))}</While>"));

        Assert.Equal("[text] = [Nothing]", Assert.Single(AssignsOf(retrofitted)));
        Assert.Contains("Task 'Next' [Sequence [Assign, NClick]]", OutlineOf(BodyOf(retrofitted)), StringComparison.Ordinal);
    }

    [Fact]
    public void AVariableInARetryScopeIsResetAtEachTry()
    {
        var retrofitted = Retrofitted(Sequence(Retry(Sequence(Declares("x:Int32", "tries"), Click("Open"), Click("Save")))));

        Assert.Equal("[tries] = [Nothing]", Assert.Single(AssignsOf(retrofitted)));
    }

    [Theory]
    [InlineData("MaxIterations='{x:Null}' CurrentIndex='{x:Null}'")]
    [InlineData("MaxIterations='-1'")]
    public void ALoopWithNoLimitGetsItsBlock(string settings) =>
        Assert.Single(Retrofitted(Sequence(PagesWith(settings))).Descendants(Blocks + "ReparoWhile"));

    [Fact]
    public void AssignsCountThePassesThatCurrentIndexCounted()
    {
        var retrofitted = Retrofitted(Sequence(Declares("scg:List(x:String)", "lines"), ForEach("x:String", "line", "[lines]", Click("Open")).Replace("<ui:ForEach ", "<ui:ForEach DisplayName='Each line' CurrentIndex='[index]' ", StringComparison.Ordinal)));

        Assert.Equal(new[] { "[index] = [-1]", "[index] = [index + 1]" }, AssignsOf(retrofitted));
        Assert.Equal(
            "Process 'Main' [Activity 'Main: steps (retrofit)' [Task 'Set index (retrofit)' [Assign]], ForEach 'Each line' [Activity 'Each line: steps (retrofit)' [Task 'Open' [Sequence [Assign, NClick]]]]]",
            OutlineOf(BodyOf(retrofitted)).Replace("[InArgument, InArgument, ", "[", StringComparison.Ordinal));
    }

    [Fact]
    public void ALoopsOwnVariableIsSetOnceBeforeIt()
    {
        var retrofitted = Retrofitted(Sequence($"<While DisplayName='Each page' Condition='[page &lt; 5]' {Id("While")}><While.Variables><Variable x:TypeArguments='x:Int32' Name='page' Default='1' /></While.Variables>{Click("Next")}</While>"));

        Assert.Equal(
            "Process 'Main' [Activity 'Main: steps (retrofit)' [Task 'Set page (retrofit)' [Assign]], While 'Each page' Condition=[page < 5] CheckFirst=True [Activity 'Each page: steps (retrofit)' [Task 'Next' [NClick]]]]",
            OutlineOf(BodyOf(retrofitted)));
    }

    [Fact]
    public void VariablesThatNeverMeetShareOneOfTheSameTypeSetAgainInTheSecondScope()
    {
        const string Text = "<Sequence.Variables><Variable x:TypeArguments='x:String' Name='text' /></Sequence.Variables>";

        var retrofitted = Retrofitted(Sequence(Named("Read", Text, Write("[text]")), Named("Check", Text, Write("[text]"))));

        Assert.Equal("text: x:String", Assert.Single(VariablesOf(retrofitted)));
        Assert.Equal("[text] = [Nothing]", Assert.Single(AssignsOf(retrofitted)));
        Assert.Equal(new[] { "[text]", "[text]" }, Written(retrofitted));
    }

    public static TheoryData<string, string, string[], string[]> Clashes => new()
    {
        {
            "another type",
            Sequence(Named("Read", Declares("x:String", "raw"), Write("[raw]")), Named("Count", Declares("x:Int32", "raw"), Write("[Raw + rawest + row.raw + \"raw\"]"))),
            new[] { "raw: x:String", "raw_2: x:Int32" },
            new[] { "[raw]", "[raw_2 + rawest + row.raw + \"raw\"]" }
        },
        {
            "a scope around it",
            Sequence(Declares("x:String", "raw"), Write("[raw]"), Named("Count", Declares("x:String", "raw"), Write("[raw]"))),
            new[] { "raw: x:String", "raw_2: x:String" },
            new[] { "[raw]", "[raw_2]" }
        },
        {
            "a new name that is taken",
            Sequence(Declares("x:String", "raw"), Declares("x:String", "raw_2"), Named("Count", Declares("x:String", "raw"), Write("[raw + raw_2]"))),
            new[] { "raw: x:String", "raw_2: x:String", "raw_3: x:String" },
            new[] { "[raw_3 + raw_2]" }
        },
        {
            "a scope in it that hides it",
            Sequence(Declares("x:String", "raw"), Named("Count", Declares("x:Int32", "raw"), Write("<wnd title='{{raw}}' />"), Try(Sequence(Declares("x:Int32", "raw"), Write("[raw]")), Log("Failed")))),
            new[] { "raw: x:String", "raw_2: x:Int32" },
            new[] { "<wnd title='{{raw_2}}' />", "[raw]" }
        },
    };

    [Theory]
    [MemberData(nameof(Clashes))]
    public void AVariableThatClashesGetsANewNameInItsExpressions(string clash, string body, string[] variables, string[] written)
    {
        var retrofitted = Retrofitted(body);

        Assert.True(variables.SequenceEqual(VariablesOf(retrofitted)), $"{clash}: {string.Join("; ", VariablesOf(retrofitted))}");
        Assert.Equal(written, Written(retrofitted));
        Assert.Contains(Of(body).Report, line => line.Code == "RP-RET-011");
    }

    [Fact]
    public void AVariableNamedAsAnArgumentGetsANewName()
    {
        const string Members = "<x:Members><x:Property Name='amount' Type='InArgument(x:Int32)' /></x:Members>";

        var retrofitted = Retrofitted(Members + Sequence(Named("Read", Declares("x:Int32", "amount"), Write("[amount]"))));

        Assert.Equal("amount_2: x:Int32", Assert.Single(VariablesOf(retrofitted)));
    }

    [Fact]
    public void AForEachOverAListVariableGoesOverItAsItIs()
    {
        var retrofitted = Retrofitted(Sequence(Declares("scg:List(x:String)", "requests"), ForEach("x:String", "request", "[requests]", Write("[request]"))));

        Assert.Equal(new[] { "requests: scg:List(x:String)", "request: x:String" }, VariablesOf(retrofitted));
        Assert.Equal(("[requests]", "[request]"), OverAndItemOf(retrofitted));
        Assert.Empty(AssignsOf(retrofitted));
    }

    public static TheoryData<string, string, string> Lists => new()
    {
        { ForEach("x:String", "line", "[text.Split(\",\"c)]", Click("Open")), "scg:List(x:String)", "[System.Linq.Enumerable.ToList(System.Linq.Enumerable.Cast(Of System.String)(text.Split(\",\"c)))]" },
        {
            ForEach("scg:Dictionary(x:String, s:Uri[])", "line", "[pages]", Click("Open")),
            "scg:List(scg:Dictionary(x:String, s:Uri[]))",
            "[System.Linq.Enumerable.ToList(System.Linq.Enumerable.Cast(Of System.Collections.Generic.Dictionary(Of System.String, System.Uri()))(pages))]"
        },
        { ForEach("ui:QueueItem", "line", "[items]", Click("Open")), "scg:List(ui:QueueItem)", "[System.Linq.Enumerable.ToList(System.Linq.Enumerable.Cast(Of QueueItem)(items))]" },
        {
            $"<ui:ForEachRow DataTable='[table]' {Id("ForEachRow")}><ui:ForEachRow.Body><ActivityAction x:TypeArguments='sd:DataRow'><ActivityAction.Argument><DelegateInArgument x:TypeArguments='sd:DataRow' Name='line' /></ActivityAction.Argument>{Click("Open")}</ActivityAction></ui:ForEachRow.Body></ui:ForEachRow>",
            "scg:List(sd:DataRow)",
            "[System.Linq.Enumerable.ToList(System.Linq.Enumerable.Cast(Of System.Data.DataRow)((table).Rows))]"
        },
    };

    [Theory]
    [MemberData(nameof(Lists))]
    public void AForEachOverAnythingElseGetsAListVariable(string loop, string type, string items)
    {
        var retrofitted = Retrofitted(Sequence(loop));

        Assert.Contains($"line_list: {type}", VariablesOf(retrofitted));
        Assert.Equal(("[line_list]", "[line]"), OverAndItemOf(retrofitted));
        Assert.Equal($"[line_list] = {items}", Assert.Single(AssignsOf(retrofitted)));
    }

    [Fact]
    public void ACSharpFileGetsCSharpExpressions()
    {
        var loop = $"<ui:ForEach x:TypeArguments='x:String' {Id("ForEach")}><ui:ForEach.Values><InArgument x:TypeArguments='scg:IEnumerable(x:String)'><mca:CSharpValue x:TypeArguments='scg:IEnumerable(x:String)'>text.Split(',')</mca:CSharpValue></InArgument></ui:ForEach.Values><ui:ForEach.Body><ActivityAction x:TypeArguments='x:String'><ActivityAction.Argument><DelegateInArgument x:TypeArguments='x:String' Name='line' /></ActivityAction.Argument>{Sequence(Declares("x:Int32", "count"), Click("Open"))}</ActivityAction></ui:ForEach.Body></ui:ForEach>";

        var retrofitted = Retrofitted(Sequence(loop));

        Assert.Equal(
            new[]
            {
                "<CSharpReference>line_list = <CSharpValue>System.Linq.Enumerable.ToList(System.Linq.Enumerable.Cast<System.String>(text.Split(',')))",
                "<CSharpReference>count = <CSharpValue>default",
            },
            AssignsOf(retrofitted));
        Assert.Equal(("<CSharpValue>line_list", "<CSharpValue>line"), OverAndItemOf(retrofitted));
    }

    [Fact]
    public void TheUiPathActivitiesAndTheirTargetsStayAsTheyWere()
    {
        const string Target = "<uix:NClick.Target><uix:TargetAnchorable FriendlyName='Approve' FullSelectorArgument='&lt;wnd ctrlname=&quot;Approve&quot; /&gt;' Guid='1' /></uix:NClick.Target>";
        var click = $"<uix:NClick ClickType='Double' DisplayName='Approve' ScopeIdentifier='2' {Id("NClick")}>{Target}</uix:NClick>";

        var retrofitted = Retrofitted(Sequence(Card(Named("Approve", Log("Start"), click))));

        var written = Workflow(click).Elements().Single();
        Assert.True(XNode.DeepEquals(written, retrofitted.Descendants(written.Name).Single()));
    }

    [Fact]
    public void ANewBlocksIdRefIsUniqueInTheFile()
    {
        var retrofitted = Retrofitted(Sequence(Click("Open"), Card(Click("Approve"), Log("Approved")), Named("Decide", Log("Start"), Click("Reject"))));

        var ids = retrofitted.Descendants().Attributes(IdRef).Select(id => id.Value).ToList();
        Assert.Equal(ids.Distinct(), ids);
        Assert.DoesNotContain(retrofitted.Descendants().Where(element => element.Name.Namespace == Blocks && !element.Name.LocalName.Contains('.')), block => block.Attribute(IdRef) is null);
    }

    [Fact]
    public void AnnotationsMoveToTheBlocks()
    {
        var retrofitted = Retrofitted(Sequence(Named("Decide", Click("Approve")).Replace("<Sequence ", "<Sequence sap2010:Annotation.AnnotationText='Only in office hours' ", StringComparison.Ordinal)));

        Assert.Equal("Only in office hours", (string?)retrofitted.Descendants(Blocks + "ReparoActivity").Single().Attribute(Presentation + "Annotation.AnnotationText"));
    }

    private static int next;

    private static string Id(string type) => $"sap2010:WorkflowViewState.IdRef='{type}_{Interlocked.Increment(ref next)}'";

    private static string Sequence(params string[] content) => $"<Sequence {Id("Sequence")}>{string.Concat(content)}</Sequence>";

    private static string Named(string name, params string[] content) => $"<Sequence DisplayName='{name}' {Id("Sequence")}>{string.Concat(content)}</Sequence>";

    private static string Declares(string type, string name) => $"<Sequence.Variables><Variable x:TypeArguments='{type}' Name='{name}' /></Sequence.Variables>";

    private static string Click(string name) => $"<uix:NClick DisplayName='{name}' {Id("NClick")}><uix:NClick.Target><uix:TargetAnchorable /></uix:NClick.Target></uix:NClick>";

    private static string Write(string text) => $"<uix:NTypeInto Text='{text.Replace("<", "&lt;", StringComparison.Ordinal).Replace("'", "&apos;", StringComparison.Ordinal)}' {Id("NTypeInto")}><uix:NTypeInto.Target><uix:TargetAnchorable /></uix:NTypeInto.Target></uix:NTypeInto>";

    private static string Log(string name) => $"<ui:LogMessage DisplayName='{name}' {Id("LogMessage")} />";

    private static string Jump(string type) => $"<ui:{type} {Id(type)} />";

    private static string Invoke(string path) => $"<ui:InvokeWorkflowFile DisplayName='{path}' WorkflowFileName='{path}' {Id("InvokeWorkflowFile")} />";

    private static string PagesWith(string settings) =>
        $"<ui:InterruptibleWhile DisplayName='Each page' Condition='[more]' {settings} {Id("InterruptibleWhile")}><ui:InterruptibleWhile.Body>{Click("Next")}</ui:InterruptibleWhile.Body></ui:InterruptibleWhile>";

    private static string Parallel(params string[] branches) => $"<Parallel DisplayName='Notify' {Id("Parallel")}>{string.Concat(branches)}</Parallel>";

    private static string Card(params string[] steps) =>
        $"<uix:NApplicationCard DisplayName='Use Spending' {Id("NApplicationCard")}><uix:NApplicationCard.Body><ActivityAction x:TypeArguments='x:Object'><ActivityAction.Argument><DelegateInArgument x:TypeArguments='x:Object' Name='WSSessionData' /></ActivityAction.Argument>{Named("Do", steps)}</ActivityAction></uix:NApplicationCard.Body></uix:NApplicationCard>";

    private static string Try(string tried, params string[] caught) =>
        $"<TryCatch DisplayName='Try Catch' {Id("TryCatch")}><TryCatch.Try>{tried}</TryCatch.Try><TryCatch.Catches>{string.Concat(caught.Select(Catch))}</TryCatch.Catches></TryCatch>";

    private static string Catch(string handler) =>
        $"<Catch x:TypeArguments='s:Exception' {Id("Catch")}><ActivityAction x:TypeArguments='s:Exception'><ActivityAction.Argument><DelegateInArgument x:TypeArguments='s:Exception' Name='exception' /></ActivityAction.Argument>{handler}</ActivityAction></Catch>";

    private static string Retry(string body) =>
        $"<ui:RetryScope DisplayName='Retry' {Id("RetryScope")}><ui:RetryScope.ActivityBody><ActivityAction>{body}</ActivityAction></ui:RetryScope.ActivityBody><ui:RetryScope.Condition><ActivityFunc x:TypeArguments='x:Boolean'>{Click("Saved")}</ActivityFunc></ui:RetryScope.Condition></ui:RetryScope>";

    private static string ForEach(string type, string item, string values, string body) =>
        $"<ui:ForEach x:TypeArguments='{type}' Values='{values.Replace("'", "&apos;", StringComparison.Ordinal)}' {Id("ForEach")}><ui:ForEach.Body><ActivityAction x:TypeArguments='{type}'><ActivityAction.Argument><DelegateInArgument x:TypeArguments='{type}' Name='{item}' /></ActivityAction.Argument>{body}</ActivityAction></ui:ForEach.Body></ui:ForEach>";

    private static XElement Workflow(string content) => XElement.Parse($"<Activity {Header} x:Class='Main'>{content}</Activity>");

    private static RetrofittedWorkflow Of(string content) => Retrofit.Of(Workflow(content), "Main", path => path == "Sign.xaml");

    private static XElement Retrofitted(string content) => Of(content).Workflow!;

    private static XElement BodyOf(XElement workflow) => workflow.Elements(Blocks + "ReparoProcess").Single();

    private static IEnumerable<string> VariablesOf(XElement workflow) =>
        workflow.Descendants(Blocks + "ReparoProcess.Variables").Elements()
            .Select(variable => $"{(string?)variable.Attribute("Name")}: {(string?)variable.Attribute(Xaml + "TypeArguments")}" + (variable.Attribute("Default") is { } first ? $" = {first.Value}" : ""));

    private static IEnumerable<string> AssignsOf(XElement workflow) =>
        workflow.Descendants().Where(element => element.Name.LocalName == "Assign").Select(assign => string.Join(" = ", assign.Elements().Select(side => ArgumentIn(side))));

    private static (string Over, string Item) OverAndItemOf(XElement workflow)
    {
        var loop = workflow.Descendants(Blocks + "ReparoForEach").Single();
        return (ArgumentIn(loop.Element(loop.Name + ".Over")!), ArgumentIn(loop.Element(loop.Name + ".Item")!));
    }

    private static string ArgumentIn(XElement property) => property.Elements().Single().Elements().SingleOrDefault() is { } expression
        ? $"<{expression.Name.LocalName}{(expression.Attribute("Value") is { } value ? $" Value='{value.Value}'" : "")}>{expression.Value}"
        : property.Value;

    private static IEnumerable<string> Written(XElement workflow) => workflow.Descendants().Where(element => element.Name.LocalName == "NTypeInto").Attributes("Text").Select(text => text.Value);

    private static string OutlineOf(XElement activity)
    {
        var isBlock = activity.Name.Namespace == Blocks;
        var settings = new[] { "Condition", "Expression", "CheckFirst", "Recoverable", "Instrumented" }
            .Where(name => isBlock && activity.Attribute(name) is not null).Select(name => $" {name}={activity.Attribute(name)!.Value}");
        var holds = PartsOf(activity).ToList();
        return (isBlock ? activity.Name.LocalName["Reparo".Length..] : activity.Name.LocalName)
            + (activity.Attribute(Xaml + "Key") is { } key ? $" {key.Value}" : "")
            + (isBlock ? $" '{(string?)activity.Attribute("DisplayName")}'" : "")
            + string.Concat(settings)
            + (holds.Count == 0 ? "" : $" [{string.Join(", ", holds)}]");
    }

    private static IEnumerable<string> PartsOf(XElement element)
    {
        foreach (var child in element.Elements())
        {
            var name = child.Name.LocalName;
            if (name is "ReparoIf.Then" or "ReparoIf.Else" or "ReparoSwitch.Cases" or "ReparoSwitch.Default" or "ReparoWhile.Condition")
            {
                yield return $"{name.Split('.')[1]}: {string.Join(", ", child.Elements().Select(OutlineOf))}";
            }
            else if (!name.EndsWith(".Target", StringComparison.Ordinal) && !name.EndsWith(".Variables", StringComparison.Ordinal) && !name.StartsWith("Assign.", StringComparison.Ordinal) && !name.EndsWith(".Argument", StringComparison.Ordinal) && name != "ActivityFunc")
            {
                foreach (var part in name.Contains('.') || name is "ActivityAction" or "Catch" ? PartsOf(child) : new[] { OutlineOf(child) })
                {
                    yield return part;
                }
            }
        }
    }
}
