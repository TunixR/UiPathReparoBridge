using System.Activities;
using System.Activities.Statements;
using System.Activities.Validation;
using System.Collections;
using System.Data;
using System.Net;
using System.Security;
using Newtonsoft.Json.Linq;
using UiPath.Core.Activities;
using UiPath.UIAutomationNext;
using UiPath.UIAutomationNext.Activities;
using Parallel = System.Activities.Statements.Parallel;
using UiPathBreak = UiPath.Core.Activities.Break;
using UiPathContinue = UiPath.Core.Activities.Continue;

namespace Reparo.UiPathBridge.Activities.Tests;

public class ValidationTests
{
    public static IEnumerable<object[]> Placements => Cases(
        Wrong(
            "Approve: error RP-VAL-001: 'Log' is outside any Reparo Task.",
            InProcess(new ReparoActivity { DisplayName = "Approve", Body = { Task(), Log() } })),
        Wrong("Process: error RP-VAL-001: 'Log' is outside any Reparo Task.", InProcess(Activity(), Log())),
        Wrong("Over budget?: error RP-VAL-001: 'Log' is outside any Reparo Task.", InProcess(If(Activity(), Log()))),
        Wrong("Process: error RP-VAL-001: 'Log' is outside any Reparo Task.", InProcess(NApplicationCard.Around(Activity(), new Sequence { Activities = { Activity(), Log() } }))),
        Wrong("Process: error RP-VAL-001: 'Sequence' is outside any Reparo Task.", InProcess(new Sequence { Activities = { Log(), Click() } })),
        Wrong("Process: error RP-VAL-001: 'Click' is outside any Reparo Task.", InProcess(NApplicationCard.Around(Click()))),
        Wrong("Process: error RP-VAL-001: 'Use Spending' is outside any Reparo Task.", InProcess(NApplicationCard.Around())),
        Wrong("Approve: error RP-VAL-001: 'RetryScope' is outside any Reparo Task.", InProcess(new ReparoActivity { DisplayName = "Approve", Body = { RetryScope.Of(Click()) } })),
        Right(InProcess(NApplicationCard.Around(new Sequence { Activities = { Activity(), RetryScope.Of(Activity()), new TryCatch { Try = Activity(), Catches = { Catching(Log()) }, Finally = Log() } } }))),
        Right(InProcess(Activity(), new Comment(), new CommentOut { Body = Log() })),

        Wrong("Process: error RP-VAL-002: 'If' is UiPath's own", InProcess(new If { Then = Activity() })),
        Wrong("Process: error RP-VAL-002: 'ForEach<String>' is UiPath's own", InProcess(NApplicationCard.Around(new UiPath.Core.Activities.ForEach<string> { Body = new() { Handler = Activity() } }))),
        Wrong("Process: error RP-VAL-002: 'Switch<Int32>' is UiPath's own", InProcess(new Switch<int> { Cases = { [1] = Activity() } })),
        Wrong("Process: error RP-VAL-002: 'IfElseIfV2' is UiPath's own", InProcess(new IfElseIfV2 { Else = Activity() })),
        Wrong("Process: error RP-VAL-002: 'Flowchart' is UiPath's own", InProcess(new Flowchart())),
        Wrong("Process: error RP-VAL-002: 'Parallel' is UiPath's own", InProcess(new Parallel { Branches = { Activity() } })),
        Wrong("Process: error RP-VAL-002: 'Pick' is UiPath's own", InProcess(new Pick())),
        Wrong("Process: error RP-VAL-002: 'StateMachine' is UiPath's own", InProcess(new StateMachine())),
        Wrong("Process: error RP-VAL-002: 'While' is UiPath's own", InProcess(new While { Body = Activity() })),
        Wrong("Process: error RP-VAL-002: 'DoWhile' is UiPath's own", InProcess(new DoWhile { Body = Activity() })),
        Wrong("Process: error RP-VAL-002: 'NCheckState' is UiPath's own", InProcess(new NCheckState { Target = new(), IfExists = Activity() })),
        Wrong("Approve: error RP-VAL-002: 'If' is UiPath's own", InProcess(new ReparoActivity { DisplayName = "Approve", Body = { new If { Then = Task() } } })),
        Wrong("Process: error RP-VAL-002: 'If' is UiPath's own", InProcess(new TryCatch { Try = Activity(), Catches = { Catching(new If { Then = Activity() }) } })),
        Wrong("Process: error RP-VAL-002: 'Switch<Int32>' is UiPath's own", InProcess(new TryCatch { Try = Activity(), Finally = new Switch<int> { Cases = { [1] = Activity() } } })),
        Wrong("Process: error RP-VAL-002: 'Flowchart' is UiPath's own", InProcess(new TryCatch { Try = Activity(), Finally = AFlowchartThatLoopsOver(Activity()) })),
        Right(InProcess(new TryCatch { Try = Activity(), Catches = { Catching(new If { Then = Log() }) }, Finally = AFlowchartThatLoopsOver(Log()) })),

        Wrong("Approve: error RP-VAL-003: 'Use Spending' is inside a Reparo Activity.", InProcess(new ReparoActivity { DisplayName = "Approve", Body = { NApplicationCard.Around(Task()) } })),
        Wrong("Approve: error RP-VAL-003: 'Use Spending' is inside a Reparo Activity.", InProcess(new ReparoActivity { DisplayName = "Approve", Body = { NApplicationCard.Around(Click()) } })),
        Wrong("Over budget?: error RP-VAL-003: 'TryCatch' is inside a Reparo Activity.", InProcess(new ReparoActivity { Body = { If(new TryCatch { Try = Task() }) } })),
        Wrong("Approve: error RP-VAL-001: 'Log' is outside any Reparo Task.", InProcess(new ReparoActivity { DisplayName = "Approve", Body = { Steps(Task(), Steps(Task(), Log())) } })),
        Right(InProcess(new ReparoActivity { Body = { new Sequence(), If(Steps(Task(), If(Task()), Task())) } })),

        Wrong("Approve: error RP-VAL-004: This block is outside a Reparo Process.", new ReparoActivity { DisplayName = "Approve", Body = { Task() } }),
        Wrong("Over budget?: error RP-VAL-004: This block is outside a Reparo Process.", new Sequence { Activities = { If(Activity()) } }),

        Wrong("Confirm: error RP-VAL-005: This Reparo Task is outside a Reparo Activity.", InProcess(If(Task()))),
        Wrong("Confirm: error RP-VAL-005: This Reparo Task is outside a Reparo Activity.", new Sequence { Activities = { Task() } }),

        Wrong("Inner: error RP-VAL-006: This Reparo Process is inside another.", InProcess(Activity(), If(new ReparoProcess { DisplayName = "Inner", Body = { Activity() } }))),
        Wrong("Inner: error RP-VAL-007: This Reparo Activity is inside another.", InProcess(new ReparoActivity { Body = { If(new ReparoActivity { DisplayName = "Inner", Body = { Task() } }) } })),
        Wrong("Inner: error RP-VAL-006: This Reparo Process is inside another.", InProcess(new ReparoActivity { Body = { Task(), new ReparoProcess { DisplayName = "Inner", Body = { Activity() } } } })));

    public static IEnumerable<object[]> TaskBodies => Cases(
        Wrong("Confirm: error RP-VAL-008: 'Over budget?' is inside this Reparo Task.", InATask(If(Activity()))),
        Wrong("Confirm: error RP-VAL-008: 'Inner' is inside this Reparo Task.", InATask(new Sequence { Activities = { Click(), new ReparoBreak { DisplayName = "Inner" } } })),
        Right(InATask(new CommentOut { Body = Task() })),

        Wrong("Confirm: error RP-VAL-009: 'If' holds UiPath activities of its own.", InATask(new Sequence { Activities = { new If { Then = Click() } } })),
        Wrong("Confirm: error RP-VAL-009: 'TimeoutScope' holds UiPath activities of its own.", InATask(new TimeoutScope { Body = Click() })),
        Wrong("Confirm: error RP-VAL-009: 'NCheckState' holds UiPath activities of its own.", InATask(new NCheckState { Target = new(), IfExists = Click() })),
        Right(InATask(new Sequence { Activities = { new NCheckState { Target = new(), IfExists = new Sequence() }, new GetOCRText { Target = new(), OCREngine = new() { Handler = new Gives<string>(() => "") } }, new MultipleAssign { AssignOperations = { new() } } } })),
        Right(InATask(new TryCatch { Try = RetryScope.Of(new AnchorBase { AnchorProvider = Log(), Action = new() { Handler = Click() } }), Catches = { Catching(Log()) }, Finally = Log() })),

        Wrong("Confirm: error RP-VAL-010: 'Use Spending' is inside this Reparo Task.", InATask(NApplicationCard.Around(Click()))),
        Wrong("Confirm: error RP-VAL-010: 'Use Spending' is inside this Reparo Task.", InATask(NApplicationCard.Around())),

        Wrong("Confirm: error RP-VAL-011: 'InvokeWorkflowFile' is inside this Reparo Task.", InATask(new Sequence { Activities = { InvokeWorkflowFile.Of("SignIn.xaml") } })),

        Wrong("Sign in: error RP-VAL-012: This Reparo Subprocess is empty.", InASubprocess(null)),
        Wrong("Sign in: error RP-VAL-012: 'Sequence' is inside this Reparo Subprocess.", InASubprocess(new Sequence { Activities = { InvokeWorkflowFile.Of("SignIn.xaml"), Log() } })),
        Wrong("Sign in: error RP-VAL-012: 'Over budget?' is inside this Reparo Subprocess.", InASubprocess(If(Activity()))),
        Right(InASubprocess(InvokeWorkflowFile.Of("SignIn.xaml"))),

        Wrong("Each request: error RP-VAL-013: 'Break' is outside any UiPath loop.", InProcess(While(new TryCatch { Try = Activity(), Catches = { Catching(new UiPathBreak()) } }))),
        Wrong("Confirm: error RP-VAL-013: 'Continue' is outside any UiPath loop.", InATask(new Sequence { Activities = { Click(), new UiPathContinue() } })),
        Wrong("Process: error RP-VAL-013: 'Break' is outside any UiPath loop.", InProcess(new TryCatch { Try = Activity(), Catches = { Catching(new If { Then = new UiPathBreak() }) } })),
        Right(InProcess(new TryCatch { Try = Activity(), Catches = { Catching(new While { Body = new If { Then = new UiPathBreak() } }) } })),

        Wrong("Leave: error RP-VAL-014: This block is outside a Reparo loop.", InProcess(Activity(), If(new ReparoBreak { DisplayName = "Leave" }))),
        Wrong("Next: error RP-VAL-014: This block is outside a Reparo loop.", new Sequence { Activities = { new ReparoContinue { DisplayName = "Next" } } }),
        Right(InProcess(While(Activity(), NApplicationCard.Around(Activity(), If(new ReparoContinue()))))));

    public static IEnumerable<object[]> Settings => Cases(
        Wrong("Over budget?: error RP-VAL-016: This block has no Condition.", InProcess(new ReparoIf { DisplayName = "Over budget?", Then = { Activity() } })),
        Wrong("Each request: error RP-VAL-016: This block has no Condition.", InProcess(new ReparoWhile { DisplayName = "Each request", Body = { Activity() } })),
        Wrong("Kind: error RP-VAL-016: This block has no Expression.", InProcess(new ReparoSwitch<int> { DisplayName = "Kind", Default = Activity() })),
        Right(InProcess(new ReparoSwitch<int> { Expression = new(new Written<int>("kind")), Default = Activity() })),

        Wrong("Each line: error RP-VAL-017: Over is blank.", Loop(over: null, item: "line")),
        Wrong("Each line: error RP-VAL-017: 'Lines' is not a Variable of the Reparo Process.", Loop(over: "Lines", item: "line")),
        Wrong("Each line: error RP-VAL-017: 'total' has the type Int32, which is not a list or an array.", Loop(over: "total", item: "line")),
        Wrong("Each line: error RP-VAL-017: 'line' has the type String, which is not a list or an array.", Loop(over: "line", item: "line")),
        Wrong("Each line: error RP-VAL-018: Item is blank.", Loop(over: "lines", item: null)),
        Wrong("Each line: error RP-VAL-018: 'inner' is not a Variable of the Reparo Process.", Loop(over: "lines", item: "inner")),
        Wrong("Each line: error RP-VAL-018: 'total' has the type Int32, but the items of 'lines' have the type String.", Loop(over: "lines", item: "total")),
        Wrong("Each line: error RP-VAL-004: This block is outside a Reparo Process.", new ReparoForEach { DisplayName = "Each line", Body = { Activity() } }),
        Right(Loop(over: "lines", item: " line ")),
        Right(Loop(over: "amounts", item: "anything")),
        Right(Loop(over: "fields", item: "field")),
        Right(Loop(over: "mixed", item: "line")));

    public static IEnumerable<object[]> Warnings => Cases(
        Wrong("Confirm: warning RP-VAL-019: This Reparo Task has 2 actions: 'Write', 'Approve'.", InATask(Steps(Click("Write"), Log(), Click("Approve")))),
        Wrong("Confirm: warning RP-VAL-019: This Reparo Task has 2 actions: 'Approve', 'Alt+A'.", InATask(Guarded(Steps(Click("Approve"), Log()), Click("Alt+A")))),
        Wrong("Confirm: warning RP-VAL-019: This Reparo Task has 2 actions: 'Try 1', 'Try 2'.", InATask(Guarded(Log(), Steps(Click("Try 1"), Click("Try 2"))))),
        Right(InATask(Guarded(Steps(Log(), new NGetText { Target = new() }, Click("Approve")), Click("Alt+A")))),
        Right(InATask(Guarded(Guarded(Click("Approve"), Click("Alt+A")), Click("Enter")))),
        Wrong("Confirm: warning RP-VAL-019: This Reparo Task has 2 actions: 'Approve', 'Alt+A'.", InATask(Guarded(RetryScope.Of(Click("Approve"), until: new Written<bool>("approved")), Click("Alt+A")))),
        Right(InATask(Guarded(RetryScope.Of(Click("Approve")), Click("Alt+A")))),
        new object[]
        {
            InATask(new TryCatch { Try = Click("Approve"), Finally = Click("Close") }),
            new[] { "Confirm: warning RP-VAL-019: This Reparo Task has 2 actions: 'Approve', 'Close'.", "Confirm: warning RP-VAL-021: 'Close' is in a Finally" },
        },

        Wrong("Confirm: warning RP-VAL-020: 'Old click' has ContinueOnError on.", InATask(OldClick(continueOnError: true))),
        Right(InATask(OldClick(continueOnError: false))),
        Right(InATask(new NClick { Target = new(), ContinueOnError = true })),

        Wrong("Confirm: warning RP-VAL-021: 'Read' is in a Finally", InATask(new TryCatch { Try = Click(), Finally = Steps(new NGetText { DisplayName = "Read", Target = new() }) })),
        Right(InATask(new TryCatch { Try = Click(), Finally = Log() })),

        Wrong("Confirm: warning RP-VAL-022: This Task is Secret, but uses Variable 'pin'", Typing(new NTypeInto { Target = new(), Text = new(new Written<string>("Pin.Trim()")) }, secret: true)),
        Wrong("Confirm: warning RP-VAL-022: This Task is Secret, but uses Variable 'pin'", Typing(new NTypeInto { Target = new(), SecureText = new(new Written<SecureString>("New NetworkCredential(\"\", $\"{pin}\").SecurePassword")) })),
        Wrong(
            "Confirm: warning RP-VAL-022: This Task is Secret, but uses Variable 'pin'",
            Typing(new NTypeInto { Target = new() { FullSelectorArgument = new(new Written<string>("\"<wnd title='\" + pin + \"' />\"")) }, SecureText = new(new Written<SecureString>("password")) })),
        Right(Typing(new NTypeInto { Target = new(), Text = new(new Written<string>("pin")) })),
        Right(Typing(new NTypeInto { Target = new(), SecureText = new(new Written<SecureString>("password")) }, secret: true)),
        Right(Typing(new NTypeInto { Target = new(), Text = new(new Written<string>("card.pin + \"pin\" + spin + \" pin \"")) }, secret: true)),

        Wrong("Sign in: warning RP-VAL-023: The path of the invoked file is an expression", InASubprocess(new InvokeWorkflowFile { WorkflowFileName = new(new Written<string>("folder + file")) })),
        Wrong("Sign in: warning RP-VAL-024: The invoke is Isolated", InASubprocess(InvokeWorkflowFile.Of("SignIn.xaml", isolated: true))),
        Right(InASubprocess(InvokeWorkflowFile.Of("SignIn.xaml", isolated: true), instrumented: true)),

        Wrong("Process: warning RP-VAL-025: Reparo can't see or change Variable 'kept': a value of type List<DataRow> can't leave the run.", With(new Variable<List<DataRow>>("kept"))),
        Wrong("Process: warning RP-VAL-025: Reparo can't see or change Variable 'kept'", With(new Variable<object>("kept"))),
        Right(With(new Variable<SecureString>("kept"))),
        Right(With(new Variable<Dictionary<string, SecureString[]>>("kept"))),
        Right(With(new Variable<NetworkCredential>("kept"))),
        Right(With(new Variable<DataTable>("kept"))),

        Wrong("Approve: warning RP-VAL-026: This block holds nothing", InProcess(new ReparoActivity { DisplayName = "Approve" })),
        Wrong("Each request: warning RP-VAL-026: This block holds nothing", InProcess(While(new CommentOut { Body = Activity() }))),
        Wrong("Over budget?: warning RP-VAL-026: This block holds nothing", InProcess(If())),
        Wrong("Approve: warning RP-VAL-026: This block holds nothing", InProcess(new ReparoActivity { DisplayName = "Approve", Body = { new Sequence() } })),
        Wrong("Kind: warning RP-VAL-026: This block holds nothing", InProcess(new ReparoSwitch<int> { DisplayName = "Kind", Expression = new(new Written<int>("kind")), Cases = { [1] = null! } })),
        Right(InProcess(new ReparoSwitch<int> { Expression = new(new Written<int>("kind")), Cases = { [1] = null!, [2] = Activity() } })),
        Right(InProcess()),

        Wrong("Leave: warning RP-VAL-027: 'Late' never runs", InProcess(While(new ReparoBreak { DisplayName = "Leave" }, new Comment(), new ReparoActivity { DisplayName = "Late", Body = { Task() } }))),
        Wrong("Leave: warning RP-VAL-027: 'Late' never runs", InProcess(While(Steps(Activity(), new ReparoContinue { DisplayName = "Leave" }, new ReparoActivity { DisplayName = "Late", Body = { Task() } })))),
        Right(InProcess(While(new TryCatch { Try = new ReparoBreak(), Finally = Activity() }, Activity()))));

    [Fact]
    public void ACorrectProcessThatUsesEveryBlockGetsNoMessage()
    {
        var process = Loop(over: "lines", item: "line");
        process.Body.Add(NApplicationCard.Around(
            Activity(),
            new ReparoSwitch<string>
            {
                Expression = new(new Written<string>("line")),
                Cases = { ["Purchase"] = Activity() },
                Default = While(If(new ReparoBreak()), new ReparoActivity { Body = { Steps(Task(), Task()), new ReparoSubprocess { Body = InvokeWorkflowFile.Of("SignIn.xaml") }, If(new ReparoContinue()) } }),
            }));

        Reports(Array.Empty<string>(), process);
    }

    [Fact]
    public void ARuleThatThrowsIsNamedAndTheOthersStillRun()
    {
        Reports(
            new[]
            {
                "Confirm: error RP-VAL-005: This Reparo Task is outside a Reparo Activity.",
                "Confirm: warning RP-VAL-028: Studio couldn't check this block for RP-VAL-008 (NotSupportedException), RP-VAL-009",
            },
            InProcess(Task(new Unreadable())));
    }

    [Theory]
    [MemberData(nameof(Warnings))]
    [MemberData(nameof(Settings))]
    [MemberData(nameof(Placements))]
    [MemberData(nameof(TaskBodies))]
    public void EachMistakeIsReportedOnceOnTheNearestBlock(Activity workflow, string[] messages) => Reports(messages, workflow);

    // Each message by its start: the rest tells the author what to do about it, and the guide says more.
    private static void Reports(string[] starts, Activity workflow)
    {
        var messages = MessagesOn(workflow);

        Assert.True(
            messages.Count == starts.Length && starts.All(start => messages.Any(message => message.StartsWith(start, StringComparison.Ordinal))),
            $"Expected:\n{string.Join('\n', starts)}\nGot:\n{string.Join('\n', messages)}");
    }

    private static List<string> MessagesOn(Activity workflow)
    {
        var results = ActivityValidationServices.Validate(workflow);
        return results.Errors.Concat(results.Warnings)
            .Where(problem => problem.Source is ReparoBlock)
            .Select(problem => $"{problem.Source.DisplayName}: {(problem.IsWarning ? "warning" : "error")} {problem.Message}")
            .ToList();
    }

    private static object[][] Cases(params object[][] cases) => cases;

    private static object[] Wrong(string message, Activity workflow) => new object[] { workflow, new[] { message } };

    private static object[] Right(Activity workflow) => new object[] { workflow, Array.Empty<string>() };

    private static ReparoProcess InProcess(params Activity[] blocks)
    {
        var process = new ReparoProcess { DisplayName = "Process" };
        foreach (var block in blocks)
        {
            process.Body.Add(block);
        }

        return process;
    }

    private static ReparoProcess InATask(Activity body) => InProcess(new ReparoActivity { Body = { Task(body) } });

    private static ReparoProcess InASubprocess(Activity? body, bool instrumented = false) =>
        InProcess(new ReparoActivity { Body = { new ReparoSubprocess { DisplayName = "Sign in", Instrumented = instrumented, Body = body } } });

    private static ReparoProcess With(Variable variable)
    {
        var process = InProcess(Activity());
        process.Variables.Add(variable);
        return process;
    }

    private static ReparoProcess Typing(NTypeInto typing, bool secret = false)
    {
        var process = InProcess(new ReparoActivity { Body = { new ReparoTask { DisplayName = "Confirm", Secret = secret, Body = Steps(typing) } } });
        process.Variables.Add(new Variable<string>("pin"));
        process.Variables.Add(new Variable<SecureString>("password"));
        return process;
    }

    private static ReparoActivity Activity() => new() { Body = { Task() } };

    private static ReparoTask Task(Activity? body = null) => new() { DisplayName = "Confirm", Body = body ?? Click() };

    private static ReparoIf If(params Activity[] then)
    {
        var branch = new ReparoIf { DisplayName = "Over budget?", Condition = new InArgument<bool>(new Written<bool>("total > budget")) };
        foreach (var block in then)
        {
            branch.Then.Add(block);
        }

        return branch;
    }

    private static ReparoWhile While(params Activity[] body)
    {
        var loop = new ReparoWhile { DisplayName = "Each request", Condition = new Written<bool>("count > 0") };
        foreach (var block in body)
        {
            loop.Body.Add(block);
        }

        return loop;
    }

    private static ReparoProcess Loop(string? over, string? item)
    {
        var loop = new ReparoForEach { DisplayName = "Each line", Body = { Activity() } };
        if (over is not null)
        {
            loop.Over = new(new Written<IList>(over));
        }

        if (item is not null)
        {
            loop.Item = new((Activity<object>)new Written<object>(item));
        }

        var process = InProcess(new Sequence { Variables = { new Variable<string>("inner") }, Activities = { loop } });
        process.Variables.Add(new Variable<List<string>>("lines"));
        process.Variables.Add(new Variable<int[]>("amounts"));
        process.Variables.Add(new Variable<ArrayList>("mixed"));
        process.Variables.Add(new Variable<JArray>("fields"));
        process.Variables.Add(new Variable<JObject>("field"));
        process.Variables.Add(new Variable<string>("line"));
        process.Variables.Add(new Variable<int>("total"));
        process.Variables.Add(new Variable<int?>("anything"));
        return process;
    }

    private static NClick Click(string name = "Click") => new() { DisplayName = name, Target = new TargetAnchorable() };

    private static Click OldClick(bool continueOnError) => new() { DisplayName = "Old click", Target = new(), ContinueOnError = continueOnError };

    private static Flowchart AFlowchartThatLoopsOver(Activity step)
    {
        var again = new FlowStep { Action = step };
        again.Next = new FlowDecision { True = again };
        return new() { StartNode = again, Nodes = { again } };
    }

    private static Sequence Steps(params Activity[] steps)
    {
        var sequence = new Sequence();
        foreach (var step in steps)
        {
            sequence.Activities.Add(step);
        }

        return sequence;
    }

    private static TryCatch Guarded(Activity tried, Activity handler) => new() { Try = tried, Catches = { Catching(handler) } };

    private static WriteLine Log() => new() { DisplayName = "Log" };

    private static Catch<Exception> Catching(Activity handler) => new() { Action = new() { Handler = handler } };

    private sealed class Unreadable : CodeActivity
    {
        public string Text => throw new NotSupportedException();

        protected override void CacheMetadata(CodeActivityMetadata metadata)
        {
        }

        protected override void Execute(CodeActivityContext context)
        {
        }
    }
}
