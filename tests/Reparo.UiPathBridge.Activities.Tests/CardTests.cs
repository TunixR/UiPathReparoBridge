using System.Activities;
using System.Activities.Statements;
using System.Collections;
using System.Linq.Expressions;
using System.Text.Json;
using NSubstitute;
using Reparo.UiPathBridge.Core;
using UiPath.UIAutomationNext.Exceptions;

namespace Reparo.UiPathBridge.Activities.Tests;

public class CardTests
{
    private static readonly string[] LastRequest =
    {
        "start app", "open 106", "check 106 paper", "check 106 toner", "start web", "approve 106", "confirm 106", "close web", "note 106", "close app",
    };

    private readonly IRecoveryClient reparo = Substitute.For<IRecoveryClient>();
    private readonly List<string> performed = new();
    private readonly Variable<List<string>> requests = new("requests", _ => new List<string> { "104", "105", "106" });
    private readonly Variable<string> request = new("request");
    private readonly Variable<List<string>> lines = new("lines", _ => new List<string> { "paper", "toner" });
    private readonly Variable<string> line = new("line");
    private readonly Dictionary<object, string> idRefs = new();
    private readonly ReparoProcess process;
    private string? failsOnce;

    public CardTests()
    {
        var open = TaskDoing("ReparoTask_1", context => "open " + request.Get(context));
        var check = TaskDoing("ReparoTask_2", context => "check " + request.Get(context) + " " + line.Get(context));
        var approve = TaskDoing("ReparoTask_3", context => "approve " + request.Get(context));
        var confirm = TaskDoing("ReparoTask_4", context => "confirm " + request.Get(context));
        var note = TaskDoing("ReparoTask_5", context => "note " + request.Get(context));
        process = new ReparoProcess
        {
            Variables = { requests, request, lines, line },
            Body =
            {
                Each("requests", "request", CardHolding(
                    "app",
                    new ReparoActivity { Body = { open } },
                    Each("lines", "line", new ReparoActivity { Body = { check } }),
                    CardHolding("web", new ReparoActivity { Body = { approve, confirm } }),
                    new ReparoActivity { Body = { note } })),
            },
        };
    }

    public static TheoryData<string, string, int[], string[]> InsideTheCards => new()
    {
        { "approve 105", "Main-ReparoTask_3", new[] { 1 }, new[] { "approve 105", "confirm 105", "close web", "note 105", "close app" } },
        { "approve 105", "Main-ReparoTask_4", new[] { 1 }, new[] { "confirm 105", "close web", "note 105", "close app" } },
        { "approve 105", "Main-ReparoTask_5", new[] { 1 }, new[] { "close web", "note 105", "close app" } },
        { "check 105 toner", "Main-ReparoTask_2", new[] { 1, 0 }, new[] { "check 105 paper", "check 105 toner", "start web", "approve 105", "confirm 105", "close web", "note 105", "close app" } },
        { "check 105 paper", "Main-ReparoTask_4", new[] { 1 }, new[] { "start web", "confirm 105", "close web", "note 105", "close app" } },
    };

    [Theory]
    [MemberData(nameof(InsideTheCards))]
    public void AJumpThatACardsOwnBlocksCanFollowKeepsItsApplicationOpen(string failing, string taskId, int[] passes, string[] restOfThePass)
    {
        failsOnce = failing;
        ReparoContinuesAt(taskId, passes);

        RunProcess();

        Assert.Equal(restOfThePass.Concat(LastRequest), AfterTheFailure(failing));
    }

    public static TheoryData<string, int[], string[]> OutOfTheCards => new()
    {
        { "Main-ReparoTask_1", new[] { 1 }, new[] { "open 105", "check 105 paper", "check 105 toner", "start web", "approve 105" } },
        { "Main-ReparoTask_2", new[] { 1, 1 }, new[] { "check 105 toner", "start web", "approve 105" } },
        { "Main-ReparoTask_5", new[] { 0 }, new[] { "start web", "close web", "note 104", "close app", "start app", "open 105" } },
        { "Main-ReparoTask_1", new[] { 2 }, new[] { "open 106", "check 106 paper", "check 106 toner", "start web", "approve 106" } },
    };

    [Theory]
    [MemberData(nameof(OutOfTheCards))]
    public void AJumpBackOrToAnotherPassClosesTheCardsAndStartsThemAgain(string taskId, int[] passes, string[] oncePassStarts)
    {
        failsOnce = "approve 105";
        ReparoContinuesAt(taskId, passes);

        RunProcess();

        Assert.Equal(new[] { "close web", "close app", "start app" }.Concat(oncePassStarts), AfterTheFailure("approve 105").Take(3 + oncePassStarts.Length));
        reparo.Received(1).ReportAsync("recovery-1", true, Arg.Any<CancellationToken>());
    }

    private static ReparoForEach Each(string over, string item, Activity body) => new()
    {
        Over = new InArgument<IList>(new Written<IList>(over)),
        Item = new InArgument<object>((Activity<object>)new Written<object>(item)),
        Body = { body },
    };

    private Card CardHolding(string app, params Activity[] held)
    {
        var body = new Sequence();
        Array.ForEach(held, body.Activities.Add);
        return new Card(app, performed) { Body = new() { Handler = body } };
    }

    private ReparoTask TaskDoing(string idRef, Expression<Func<ActivityContext, string>> what)
    {
        var block = new ReparoTask { Body = new Perform(what, Did) };
        idRefs[block] = idRef;
        return block;
    }

    private void Did(string what)
    {
        performed.Add(what);
        if (what == failsOnce)
        {
            failsOnce = null;
            throw new NodeNotFoundException();
        }
    }

    private IEnumerable<string> AfterTheFailure(string failing) => performed.SkipWhile(done => done != failing).Skip(1);

    private void ReparoContinuesAt(string taskId, int[] passes) =>
        reparo.RecoverAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(
            new RecoveryEnd(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: false, taskId, passes, new Dictionary<string, JsonElement>())));

    private void RunProcess() => CompiledWorkflow.Run(process, idRefs: idRefs, reparo: reparo);
}
