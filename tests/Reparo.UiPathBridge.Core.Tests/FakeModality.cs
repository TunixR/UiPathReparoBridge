using System.Text.Json;

namespace Reparo.UiPathBridge.Core.Tests;

internal sealed class FakeModality : IModality
{
    public FakeModality(string name = "vision", string aims = "coordinates")
    {
        Name = name;
        Aimed = aims;
    }

    public string Name { get; }

    public string Aimed { get; }

    public Func<string, JsonElement, ActionReply> Acts { get; set; } = (actionType, _) => ActionReply.Done(actionType);

    public byte[] Screenshot { get; set; } = { 0xFF, 0xD8, 0xFF, 0xD9 };

    public Exception? ReleaseThrows { get; set; }

    public List<(string ActionType, string Inputs)> Actions { get; } = new();

    public int Released { get; private set; }

    public bool Aims(string targetKind) => targetKind == Aimed;

    public byte[] Observe() => Screenshot;

    public ActionReply Act(string actionType, JsonElement inputs, CancellationToken cancellation)
    {
        Actions.Add((actionType, inputs.GetRawText()));
        return Acts(actionType, inputs);
    }

    public void Release()
    {
        Released++;
        if (ReleaseThrows is not null)
        {
            throw ReleaseThrows;
        }
    }
}
