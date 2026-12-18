using System.Activities;
using System.Activities.Statements;
using System.Drawing;
using System.Text.Json;
using NSubstitute;
using Reparo.UiPathBridge.Core;
using UiPath.UIAutomationNext.Exceptions;

namespace Reparo.UiPathBridge.Activities.Tests;

public class VariablesTests
{
    private readonly IRecoveryClient reparo = Substitute.For<IRecoveryClient>();
    private readonly List<string> logged = new();
    private readonly ReparoProcess process = new();
    private JsonElement sent;

    [Fact]
    public void TheFailedTaskRunsAgainWithTheValueItStartedWith()
    {
        ReparoReturns("{}");

        var seen = ValuesTheFailingEventStartsWith(new Variable<int>("amount", _ => 400), onFailure: _ => 0);

        Assert.Equal(new[] { 400, 400 }, seen);
        Assert.Equal(@"{""amount"":400}", sent.GetRawText());
    }

    [Fact]
    public void AReadOnlyVariableDoesNotStopTheTaskFromRunningAgain()
    {
        ReparoReturns(@"{""budget"":500}");

        process.Variables.Add(new Variable<int>("budget", _ => 900) { Modifiers = VariableModifiers.ReadOnly });

        var seen = ValuesTheFailingEventStartsWith(new Variable<int>("amount", _ => 400), onFailure: _ => 0);

        Assert.Equal(new[] { 400, 400 }, seen);
    }

    [Fact]
    public void AVariableKeptLiveComesBackAsTheSameObject()
    {
        ReparoReturns("{}");
        using var signature = new Bitmap(1, 1);

        var seen = ValuesTheFailingEventStartsWith<Image?>(new("signature", _ => signature), onFailure: _ => null);

        Assert.All(seen, value => Assert.Same(signature, value));
        Assert.Equal(2, seen.Count);
        Assert.Equal("{}", sent.GetRawText());
        Assert.Contains($"[Reparo.run] Reparo can't see or change these Variables: signature (System.Drawing.Image) (case_id={CompiledWorkflow.JobKey})", logged);
    }

    [Fact]
    public void AUiPathVariableOfTheSameNameInsideIsNotTouched()
    {
        ReparoReturns(@"{""amount"":500}");
        var inner = new Variable<int>("amount", _ => 1);

        var seen = ValuesTheFailingEventStartsWith(new Variable<int>("amount", _ => 400), onFailure: _ => 0, inner);

        Assert.Equal(new[] { 400, 500 }, seen);
        Assert.Equal(@"{""amount"":400}", sent.GetRawText());
    }

    private void ReparoReturns(string variables) =>
        reparo.RecoverAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(call =>
        {
            sent = JsonDocument.Parse(call.Arg<string>()).RootElement.GetProperty("variables");
            var returned = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(variables)!;
            return new RecoveryEnd(RecoveryEnding.Recovered, new Done("recovery-1", ProcessFinished: false, "Main-ReparoTask_1", Array.Empty<int>(), returned));
        });

    private List<T> ValuesTheFailingEventStartsWith<T>(Variable<T> variable, Func<T, T> onFailure, params Variable[] inside)
    {
        var seen = new List<T>();
        var change = new Change<T>(variable, value =>
        {
            seen.Add(value);
            return seen.Count == 1 ? onFailure(value) : value;
        });
        var click = new Do(() =>
        {
            if (seen.Count == 1)
            {
                throw new NodeNotFoundException();
            }
        });
        var failing = new ReparoTask { Body = new Sequence { Activities = { change, click } } };
        var card = new Sequence { Activities = { new ReparoActivity { Body = { failing } } } };
        Array.ForEach(inside, card.Variables.Add);
        process.Variables.Add(variable);
        process.Body.Add(card);
        CompiledWorkflow.Run(process, idRefs: new() { [failing] = "ReparoTask_1" }, reparo: reparo, logged: logged);
        return seen;
    }
}
