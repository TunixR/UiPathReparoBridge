using System.Text.Json;

namespace Reparo.UiPathBridge.Core;

/// <summary>
/// One Modality for the length of one Recovery. Of its own failures, <see cref="Observe"/> and <see cref="Act"/> throw only
/// <see cref="SessionLostException"/>: every other one goes into the Observation or the reply.
/// </summary>
public interface IModality
{
    string Name { get; }

    bool Aims(string targetKind);

    byte[] Observe();

    ActionReply Act(string actionType, JsonElement inputs, CancellationToken cancellation);

    void Release();
}
