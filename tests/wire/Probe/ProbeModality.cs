using System.Text.Json;
using Reparo.UiPathBridge.Core;
using Reparo.UiPathBridge.Core.Vision;

/// <summary>
/// Stands in for the vision Modality, which needs a Windows desktop: the wire suite tests how the Bridge serves Reparo. It
/// sends the vision Modality's own definitions, so FakeReparo checks those too.
/// </summary>
internal sealed class ProbeModality : IModality
{
    private static readonly byte[] Screenshot = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "screenshot.jpg"));

    public string Name => "vision";

    public IReadOnlyList<RecoveryActionDefinition> Actions { get; } =
    [
        .. VisionModality.Definitions,
        new("refuse", "Be refused."),
        new("lose_session", "Lose the Windows session."),
        new("take_two_seconds", "Take two seconds."),
    ];

    public Observation Observe() => new(Environment.GetEnvironmentVariable("PROBE_TEXT"), Environment.GetEnvironmentVariable("PROBE_BLIND") is null ? Screenshot : null);

    public ActionReply Act(string actionType, JsonElement inputs)
    {
        Console.WriteLine($"Acted {actionType} {inputs.GetRawText()}");
        switch (actionType)
        {
            case "lose_session":
                throw new SessionLostException("the screen is locked or on a secure desktop");
            case "refuse":
                return ActionReply.Refused(actionType, "the probe refuses it");
            case "take_two_seconds":
                Thread.Sleep(TimeSpan.FromSeconds(2));
                return ActionReply.Done(actionType);
            default:
                return ActionReply.Done(actionType);
        }
    }

    public void Release() => Console.WriteLine("Released");
}
