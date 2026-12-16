using System.Activities;
using System.Globalization;
using Reparo.UiPathBridge.Core;

namespace Reparo.UiPathBridge.Activities;

public sealed class ReparoSwitch<T> : ReparoBlock
    where T : notnull
{
    public InArgument<T> Expression { get; set; } = new();

    public IDictionary<T, Activity> Cases { get; } = new Dictionary<T, Activity>();

    public Activity? Default { get; set; }

    internal override Shape Shape => Shape.Switch;

    internal override IReadOnlyList<BlockArm> Arms =>
        Cases.Select(@case => new BlockArm(Holding(@case.Value), $"Case {Convert.ToString(@case.Key, CultureInfo.InvariantCulture)}"))
            .Append(new BlockArm(Holding(Default), "Default"))
            .ToList();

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
