namespace Reparo.UiPathBridge.Core;

// The description is never UiPath's message: it can hold a selector or a value the Event typed.
public sealed record UiError(ErrorCode Code, string Description);
