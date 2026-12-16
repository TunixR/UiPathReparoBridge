using System.Text.Json;

namespace Reparo.UiPathBridge.Core.Tests;

public class FurtherControlFlowTests
{
    private const string Queues = "Main-ReparoForEach_1";
    private const string Queue = "Main-ReparoWhile_1";
    private const string Approve = "Main-ReparoEvent_2";
    private const string NotSaved = "Main-ReparoWhile_2";
    private const string Save = "Main-ReparoEvent_4";
    private const string QueueState = "Main-ReparoSwitch_1";
    private const string Archive = "Main-ReparoEvent_6";
    private const string Work = "Main-ReparoActivity_1";
    private const string AlreadyDone = "Main-ReparoIf_1";
    private const string LastOne = "Main-ReparoIf_2";
    private const string Skip = "Main-ReparoContinue_1";
    private const string Stop = "Main-ReparoBreak_1";

    private static readonly BlockDefinition Definition = Blocks.Sequence(
        "Main-ReparoProcess_1",
        "Work the queue",
        Blocks.ForEach(
            Queues,
            "Each queue",
            "queues",
            "queue",
            Blocks.Sequence(
                Work,
                "Work the queue",
                Blocks.While(
                    Queue,
                    "Requests left?",
                    Blocks.Event("Main-ReparoEvent_1", "Open the next request"),
                    Blocks.If(AlreadyDone, "Already done?", new[] { Blocks.Continue(Skip) }, Array.Empty<BlockDefinition>()),
                    Blocks.Event(Approve, "Approve"),
                    Blocks.If(LastOne, "Last one?", new[] { Blocks.Break(Stop) }, Array.Empty<BlockDefinition>())),
                Blocks.Event("Main-ReparoEvent_3", "Close the queue"),
                Blocks.DoWhile(NotSaved, "Not saved yet?", Blocks.Event(Save, "Save")),
                Blocks.Switch(
                    QueueState,
                    "Queue state?",
                    ("Case Open", new[] { Blocks.Event("Main-ReparoEvent_5", "Reopen") }),
                    ("Default", new[] { Blocks.Event(Archive, "Archive") })))));

    private static readonly Failure ElementMissing = new(FailureKind.UiFailure, new(ErrorCode.UiElementTimeout, "The UI element this Event acts on was not found (NodeNotFoundException)."));

    private readonly ScriptedReparo reparo = new();
    private readonly List<string> logged = new();
    private readonly Run run;

    public FurtherControlFlowTests() =>
        run = new(Definition, new(ModelFormat.Compact, new WorkflowFile(@"C:\project", "Main.xaml")), reparo, _ => new Modalities(), (level, message) => logged.Add($"{level} {message}"));

    [Fact]
    public void BreakCompletesTheBlocksUpToItsLoopAndTheLoopItself()
    {
        run.EnterPass(Queue, 0);

        run.Jump(Stop);

        Assert.Equal(new[] { NextStep.SkipRest, NextStep.SkipRest, NextStep.RunNextChild }, new[] { run.StepFor(LastOne), run.StepFor(Queue), run.StepFor(Work) });
    }

    [Theory]
    [InlineData("Main-ReparoBreak_9", "Reparo Break or Reparo Continue 'Main-ReparoBreak_9' sits outside every Reparo For Each and Reparo While, or inside a Reparo Event.")]
    [InlineData("Main-ReparoBreak_2", "Reparo Break or Reparo Continue 'Break' sits outside every Reparo For Each and Reparo While, or inside a Reparo Event.")]
    public void AJumpWithNoLoopAroundItIsAProcessBug(string jump, string reason)
    {
        var outside = new Run(
            Blocks.Sequence("Main-ReparoProcess_1", "Work", Blocks.Sequence(Work, "Work", Blocks.Event("Main-ReparoEvent_1", "Open"), Blocks.Break("Main-ReparoBreak_2"))),
            new(ModelFormat.Compact, new WorkflowFile(@"C:\project", "Main.xaml")),
            reparo,
            _ => new Modalities(),
            (_, _) => { });

        Assert.Equal(reason, Assert.Throws<ProcessBugException>(() => outside.Jump(jump)).Reason);
    }

    [Fact]
    public void ContinueCompletesTheBlocksUpToItsLoopWhichTakesItsNextPass()
    {
        run.EnterPass(Queue, 0);

        run.Jump(Skip);

        Assert.Equal(new[] { NextStep.SkipRest, NextStep.NextPass, NextStep.RunNextChild }, new[] { run.StepFor(AlreadyDone), run.StepFor(Queue), run.StepFor(Queue) });
    }

    public static TheoryData<string, int[]> WhilePassesInRange => new()
    {
        { Approve, new[] { 1, 2 } },
        { Approve, new[] { 0, 4 } },
        { Approve, new[] { 2, 0 } },
        { Save, new[] { 1, 0 } },
    };

    [Theory]
    [MemberData(nameof(WhilePassesInRange))]
    public async Task AWhilePassGoesUpToOnePastTheHighestTheRunStartedUnderTheSameOuterPasses(string eventId, int[] passes)
    {
        await FailAfterTwoQueuesAsync(eventId, passes);

        Assert.Contains(logged, line => line.Contains("Reparo recovered the UI: the run goes on at Event", StringComparison.Ordinal));
    }

    public static TheoryData<string, int[], string> WhilePassesOutOfRange => new()
    {
        { Approve, new[] { 1, 3 }, "it names pass 3 of loop 'Requests left?', but the run reached only pass 1 of it" },
        { Approve, new[] { 2, 1 }, "it names pass 1 of loop 'Requests left?', which the run never entered" },
        { Save, new[] { 1, 1 }, "it names pass 1 of loop 'Not saved yet?', which the run never entered" },
    };

    [Theory]
    [MemberData(nameof(WhilePassesOutOfRange))]
    public async Task AnyOtherWhilePassIsRejected(string eventId, int[] passes, string rejection)
    {
        await FailAfterTwoQueuesAsync(eventId, passes);

        Assert.Contains($"Warning [Reparo.recovery] Reparo's Continuation can't be followed: {rejection} (case_id=1, activity_id={Work}, event_id={Approve}, loop_iteration=[1,1])", logged);
        Assert.Equal(NextStep.RunNextChild, run.StepFor(Approve));
    }

    [Fact]
    public async Task ReparosPassWinsOverAWhilesConditionWithAWarning()
    {
        await FailAfterTwoQueuesAsync(Approve, new[] { 1, 2 });

        run.EnterPass(Queue, 2, conditionPicksIt: false);

        Assert.Contains("Warning [Reparo.run] Reparo's Continuation takes pass 2 of 'Requests left?', which its condition doesn't pick (case_id=1)", logged);
    }

    [Fact]
    public async Task ReparosCaseWinsOverASwitchsExpressionWithAWarning()
    {
        await FailAfterTwoQueuesAsync(Archive, new[] { 1 });

        Assert.Equal(new NextStep(StepKind.Enter, 1, 0, Archive), run.StepFor(QueueState, armPicked: 0));
        Assert.Contains("Warning [Reparo.run] Reparo's Continuation takes the Default arm of 'Queue state?', which its expression doesn't pick (case_id=1)", logged);
    }

    // The first queue's loop runs passes 0 to 3, and the second queue's fails in pass 1.
    private async Task FailAfterTwoQueuesAsync(string eventId, int[] passes)
    {
        run.EnterPass(Queues, 0);
        foreach (var pass in new[] { 0, 1, 2, 3 })
        {
            run.EnterPass(Queue, pass);
        }

        run.LeaveLoop(Queue);
        run.EnterPass(Queues, 1);
        run.EnterPass(Queue, 0);
        run.EnterPass(Queue, 1);
        reparo.Answer = new(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: false, eventId, passes, new Dictionary<string, JsonElement>()));

        run.EnterEvent();
        await run.RecoveryOf(Approve, ElementMissing, application: null)!(default);
    }
}
