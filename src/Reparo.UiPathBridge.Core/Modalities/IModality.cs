using System.Text.Json;

namespace Reparo.UiPathBridge.Core;

/// <summary>
/// One Modality for the length of one Recovery. Of its own failures, <see cref="Observe"/> and <see cref="Act"/> throw only
/// <see cref="SessionLostException"/>: every other one goes into the Observation or the reply.
/// </summary>
public interface IModality
{
    string Name { get; }

    IReadOnlyList<RecoveryActionDefinition> Actions { get; }

    /// <summary>What the UI shows at this moment, settled or not.</summary>
    Observation Observe();

    /// <summary>Performs the one of <see cref="Actions"/> named <paramref name="actionType"/>.</summary>
    ActionReply Act(string actionType, JsonElement inputs);

    void Release();
}
