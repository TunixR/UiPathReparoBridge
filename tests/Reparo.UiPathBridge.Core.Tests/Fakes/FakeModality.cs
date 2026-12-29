using System.Text.Json;

namespace Reparo.UiPathBridge.Core.Tests;

internal sealed class FakeModality : IModality
{
    public FakeModality(string name = "vision", params string[] actions)
    {
        Name = name;
        Actions = actions.Select(action => new RecoveryActionDefinition(action, $"Do {action}.")).ToList();
    }

    public string Name { get; }

    public IReadOnlyList<RecoveryActionDefinition> Actions { get; set; }

    public Func<string, JsonElement, ActionReply> Acts { get; set; } = (actionType, _) => ActionReply.Done(actionType);

    public Func<Observation> Shows { get; set; } = () => new(Text: null, Jpeg: new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 });

    public Exception? ReleaseThrows { get; set; }

    public List<(string ActionType, string Inputs)> Acted { get; } = new();

    public int Released { get; private set; }

    public Observation Observe() => Shows();

    public ActionReply Act(string actionType, JsonElement inputs)
    {
        Acted.Add((actionType, inputs.GetRawText()));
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
