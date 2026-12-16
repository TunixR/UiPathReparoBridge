using System.Activities;
using System.Collections.ObjectModel;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

public abstract class ReparoContainer : ReparoBlock
{
    public Collection<Activity> Body { get; } = new();

    internal override Shape Shape => Shape.Sequence;

    internal override IReadOnlyList<BlockArm> Arms => new BlockArm[] { new(Body) };
}
