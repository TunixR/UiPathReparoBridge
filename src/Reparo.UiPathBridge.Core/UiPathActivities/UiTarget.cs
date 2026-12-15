namespace Reparo.UiPathBridge.Core;

public abstract record UiTarget(string? Selector);

public sealed record ModernTarget(string? FriendlyName, string? Text, string? Selector) : UiTarget(Selector);

public sealed record ClassicTarget(string? Selector) : UiTarget(Selector);
