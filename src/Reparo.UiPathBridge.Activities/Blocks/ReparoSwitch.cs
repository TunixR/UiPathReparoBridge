using System.Activities;
using System.ComponentModel;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

[Designer(typeof(ReparoSwitchDesigner))]
[DisplayName("Reparo Switch")]
[Description("Runs the case whose value equals the expression, or the Default.")]
public sealed class ReparoSwitch<T> : ReparoBlock
    where T : notnull
{
    [Category("Reparo")]
    public InArgument<T> Expression { get; set; } = new();

    [Browsable(false)]
    public IDictionary<T, Activity> Cases { get; } = new Dictionary<T, Activity>();

    [Browsable(false)]
    public Activity? Default { get; set; }

    internal override Shape Shape => Shape.Switch;

    internal override IReadOnlyList<BlockArm> Arms =>
        Cases.Select(@case => new BlockArm(Holding(@case.Value), BlockArm.LabelOfCase(@case.Key)))
            .Append(new BlockArm(Holding(Default), "Default"))
            .ToList();

    internal override (string Property, Activity? Expression)? DecidedBy => (nameof(Expression), Expression?.Expression);

    protected override void CacheMetadata(NativeActivityMetadata metadata)
    {
        base.CacheMetadata(metadata);
        foreach (var body in Cases.Values.Where(body => body is not null))
        {
            metadata.AddChild(body);
        }
    }

    private protected override int? ConditionArm(NativeActivityContext context)
    {
        var picked = Cases.Keys.ToList().IndexOf(Expression.Get(context));
        return picked < 0 ? Cases.Count : picked;
    }

    private static IList<Activity> Holding(Activity? body) => body is null ? Array.Empty<Activity>() : new[] { body };
}
