using System.Activities;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Markup;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

[ContentProperty(nameof(Body))]
public abstract class ReparoContainer : ReparoBlock
{
    [Browsable(false)]
    public Collection<Activity> Body { get; } = new();

    internal override Shape Shape => Shape.Sequence;

    internal override IReadOnlyList<BlockArm> Arms => new BlockArm[] { new(Body) };
}
