using System.Text.Json;
using Reparo.UiPathBridge.Core;

/// <summary>Stands in for the vision Modality, which needs a Windows desktop: the wire suite tests how the Bridge serves Reparo.</summary>
internal sealed class ProbeModality : IModality
{
    private static readonly byte[] Screenshot = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "screenshot.jpg"));

    public string Name => "vision";

    public bool Aims(string targetKind) => targetKind == "coordinates";

    public byte[] Observe() => Screenshot;

    public ActionReply Act(string actionType, JsonElement inputs, CancellationToken cancellation)
    {
        Console.WriteLine($"Acted {actionType} {inputs.GetRawText()}");
        return actionType switch
        {
            "lose_session" => throw new SessionLostException("the screen is locked or on a secure desktop"),
            "refuse" => ActionReply.Refused(actionType, "the probe refuses it"),
            _ => ActionReply.Done(actionType),
        };
    }

    public void Release() => Console.WriteLine("Released");
}
