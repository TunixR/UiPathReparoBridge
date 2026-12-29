using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Reparo.UiPathBridge.Core.Tests;

public class ModalitiesTests
{
    private readonly FakeModality dom = new("dom", "click_element");
    private readonly FakeModality vision = new("vision", "click", "hover");

    [Fact]
    public void ReparoIsOfferedTheActionsOfEveryModality()
    {
        Assert.Equal(new[] { "click_element", "click", "hover" }, new Modalities(dom, vision).Actions.Select(action => action.Name));
    }

    [Fact]
    public void AnActionGoesToTheModalityThatDefinesIt()
    {
        var reply = new Modalities(dom, vision).Act(Action("click", "{'point': {'x': 10, 'y': 20}}"));

        Assert.Equal(ActionReply.Done("click"), reply);
        Assert.Equal(("click", "{\"point\": {\"x\": 10, \"y\": 20}}"), Assert.Single(vision.Acted));
        Assert.Empty(dom.Acted);
    }

    [Fact]
    public void TwoModalitiesMayNotDefineAnActionOfTheSameName()
    {
        Assert.Throws<ArgumentException>(() => new Modalities(vision, new FakeModality("dom", "click")));
    }

    public static TheoryData<string, ActionReply> NoAction => new()
    {
        { "[]", ActionReply.Refused("unknown", "Invalid action content") },
        { "{'action_type': 'click'}", ActionReply.Refused("click", "action_inputs must be an object") },
        { "{'action_type': 'click', 'action_inputs': []}", ActionReply.Refused("click", "action_inputs must be an object") },
        { "{'action_type': 'wait', 'action_inputs': {}}", ActionReply.Refused("wait", "Unsupported action_type: wait") },
    };

    [Theory]
    [MemberData(nameof(NoAction))]
    public void WhatNoModalityCanDoIsRefusedWithTheReason(string content, ActionReply refused)
    {
        var reply = new Modalities(vision).Act(Json(content));

        Assert.Equal(refused, reply);
        Assert.Empty(vision.Acted);
    }

    [Fact]
    public void AModalityThatBreaksRefusesTheActionRatherThanEndTheRecovery()
    {
        vision.Acts = (_, _) => throw new InvalidOperationException();

        var reply = new Modalities(vision).Act(Action("hover", "{}"));

        Assert.Equal(ActionReply.Refused("hover", "the action failed (InvalidOperationException)"), reply);
    }

    [Fact]
    public void ALostSessionEndsTheRecovery()
    {
        vision.Acts = (_, _) => throw new SessionLostException("the screen is locked or on a secure desktop");

        Assert.Throws<SessionLostException>(() => new Modalities(vision).Act(Action("hover", "{}")));
    }

    [Fact]
    public void AnObservationHasTheTextOfEveryModalityAndTheFirstImage()
    {
        dom.Shows = () => new("a page", Jpeg: null);
        vision.Shows = () => new("a window", Image("first"));
        var second = new FakeModality("second") { Shows = () => new(Text: null, Image("second")) };

        var seen = new Modalities(dom, vision, second).Observe(default);

        Assert.Equal("a page\n\na window", seen.Text);
        Assert.Equal(Image("first"), seen.Jpeg);
    }

    [Fact]
    public void AnObservationWaitsForAnActionThatTakesAMomentToShow()
    {
        var acted = Stopwatch.StartNew();
        vision.Shows = () => new(Text: null, Image(acted.Elapsed < TimeSpan.FromSeconds(0.8) ? "before" : "after"));

        Assert.Equal(Image("after"), new Modalities(vision).Observe(default).Jpeg);
    }

    [Fact]
    public void AnObservationIsTheFirstScreenSeenTwiceInARow()
    {
        var screens = new Queue<string>(new[] { "opening", "half open", "open", "open", "later" });
        vision.Shows = () => new(Text: null, Image(screens.Dequeue()));

        Assert.Equal(Image("open"), new Modalities(vision).Observe(default).Jpeg);
    }

    [Fact]
    public void AScreenThatNeverSettlesIsShownAsItIsAfterFiveSeconds()
    {
        var frame = 0;
        vision.Shows = () => new(Text: null, Image($"frame {++frame}"));
        var asked = Stopwatch.StartNew();

        var seen = new Modalities(vision).Observe(default);

        Assert.InRange(asked.Elapsed, TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8));
        Assert.Equal(Image($"frame {frame}"), seen.Jpeg);
    }

    [Fact]
    public void AnObservationStopsWaitingWhenTheJobEnds()
    {
        using var ended = new CancellationTokenSource();
        ended.Cancel();
        var frame = 0;
        vision.Shows = () => new(Text: null, Image($"frame {++frame}"));

        _ = new Modalities(vision).Observe(ended.Token);

        Assert.Equal(1, frame);
    }

    [Fact]
    public void EveryModalityIsReleasedWhenOneCannotBe()
    {
        var logged = new List<string>();
        dom.ReleaseThrows = new InvalidOperationException();

        new Modalities(dom, vision).Release((level, message) => logged.Add($"{level} {message}"));

        Assert.Equal((1, 1), (dom.Released, vision.Released));
        Assert.Equal("Warning The dom Modality could not release what it held: InvalidOperationException", Assert.Single(logged));
    }

    private static byte[] Image(string shown) => Encoding.UTF8.GetBytes(shown);

    private static JsonElement Action(string actionType, string inputs) =>
        Json($"{{'action_type': '{actionType}', 'action_inputs': {inputs}}}");

    private static JsonElement Json(string text) => JsonDocument.Parse(text.Replace('\'', '"')).RootElement;
}
