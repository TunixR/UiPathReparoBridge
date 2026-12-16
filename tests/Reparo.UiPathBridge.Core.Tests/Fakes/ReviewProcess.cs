namespace Reparo.UiPathBridge.Core.Tests;

internal static class ReviewProcess
{
    public const string Process = "Main-ReparoProcess_1";
    public const string OpenList = "Main-ReparoEvent_1";
    public const string Requests = "Main-ReparoForEach_1";
    public const string Review = "Main-ReparoActivity_2";
    public const string OpenRequest = "Main-ReparoEvent_2";
    public const string Lines = "Main-ReparoForEach_2";
    public const string CheckLine = "Main-ReparoEvent_3";
    public const string OverBudget = "Main-ReparoIf_1";
    public const string Escalate = "Main-ReparoEvent_4";
    public const string Approve = "Main-ReparoEvent_5";

    public static readonly BlockDefinition Definition = Blocks.Sequence(
        Process,
        "Approve the spending requests",
        Blocks.Sequence("Main-ReparoActivity_1", "Open the requests", Blocks.Event(OpenList, "Open the list")),
        Blocks.ForEach(
            Requests,
            "Each request",
            "requests",
            "request",
            Blocks.Sequence(
                Review,
                "Review the request",
                Blocks.Event(OpenRequest, "Open the request"),
                Blocks.ForEach(Lines, "Each line", "lines", "line", Blocks.Event(CheckLine, "Check the line")),
                Blocks.If(OverBudget, "Over budget?", new[] { Blocks.Event(Escalate, "Escalate") }, new[] { Blocks.Event(Approve, "Approve") }))));
}
