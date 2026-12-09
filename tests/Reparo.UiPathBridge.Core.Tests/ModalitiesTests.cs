using System.Diagnostics;
using System.Text.Json;

namespace Reparo.UiPathBridge.Core.Tests;

public class ModalitiesTests
{
    private readonly FakeModality dom = new("dom", aims: "selector");
    private readonly FakeModality vision = new();

    [Fact]
    public void AnActionWithABoxGoesToTheModalityThatAimsAtCoordinates()
    {
        var reply = new Modalities(dom, vision).Act(Action("left_single", "{'start_box': [10, 20]}"), default);

        Assert.Equal(ActionReply.Done("left_single"), reply);
        Assert.Equal(("left_single", "{\"start_box\": [10, 20]}"), Assert.Single(vision.Actions));
        Assert.Empty(dom.Actions);
    }

    [Fact]
    public void AnActionNamesTheModalityThatAimsItByItsTarget()
    {
        new Modalities(vision, dom).Act(Action("left_single", "{'target': {'by': 'selector'}, 'start_box': [10, 20]}"), default);

        Assert.Single(dom.Actions);
        Assert.Empty(vision.Actions);
    }

    [Fact]
    public void AnActionWithoutATargetGoesToTheMostPreferredModality()
    {
        new Modalities(dom, vision).Act(Action("wait", "{'seconds': 1}"), default);

        Assert.Single(dom.Actions);
    }

    [Fact]
    public void AnActionWithoutInputsGetsNone()
    {
        new Modalities(vision).Act(Json("{'action_type': 'wait'}"), default);

        Assert.Equal(("wait", "{}"), Assert.Single(vision.Actions));
    }

    public static TheoryData<string, ActionReply> NoAction => new()
    {
        { "[]", ActionReply.Refused("unknown", "Invalid action content") },
        { "{'action_type': 'type', 'action_inputs': []}", ActionReply.Refused("type", "action_inputs must be an object") },
        { "{'action_type': 'click', 'action_inputs': {'target': {'by': 'selector'}}}", ActionReply.Refused("click", "selector targeting not supported by this robot") },
    };

    [Theory]
    [MemberData(nameof(NoAction))]
    public void WhatNoModalityCanDoIsRefusedWithTheReason(string content, ActionReply refused)
    {
        var reply = new Modalities(vision).Act(Json(content), default);

        Assert.Equal(refused, reply);
        Assert.Empty(vision.Actions);
    }

    [Fact]
    public void ARobotWithoutModalitiesRefusesEveryAction()
    {
        Assert.Equal(ActionReply.Refused("wait", "this robot has no Modality"), new Modalities().Act(Action("wait", "{}"), default));
    }

    [Fact]
    public void AModalityThatBreaksRefusesTheActionRatherThanEndTheRecovery()
    {
        vision.Acts = (_, _) => throw new InvalidOperationException();

        var reply = new Modalities(vision).Act(Action("hover", "{'start_box': [1, 2]}"), default);

        Assert.Equal(ActionReply.Refused("hover", "the action failed (InvalidOperationException)"), reply);
    }

    [Fact]
    public void ALostSessionEndsTheRecovery()
    {
        vision.Acts = (_, _) => throw new SessionLostException("the screen is locked or on a secure desktop");

        Assert.Throws<SessionLostException>(() => new Modalities(vision).Act(Action("hover", "{'start_box': [1, 2]}"), default));
    }

    [Fact]
    public void TheScreenshotIsTheVisionModalitys()
    {
        Assert.Equal(vision.Screenshot, new Modalities(dom, vision).Screenshot());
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

    private static JsonElement Action(string actionType, string inputs) =>
        Json($"{{'action_type': '{actionType}', 'action_inputs': {inputs}}}");

    private static JsonElement Json(string text) => JsonDocument.Parse(text.Replace('\'', '"')).RootElement;
}
