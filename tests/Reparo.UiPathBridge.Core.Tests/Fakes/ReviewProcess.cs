namespace Reparo.UiPathBridge.Core.Tests;

internal static class ReviewProcess
{
    public const string Process = "Main-ReparoProcess_1";
    public const string OpenList = "Main-ReparoTask_1";
    public const string Requests = "Main-ReparoForEach_1";
    public const string Review = "Main-ReparoActivity_2";
    public const string OpenRequest = "Main-ReparoTask_2";
    public const string Lines = "Main-ReparoForEach_2";
    public const string CheckLine = "Main-ReparoTask_3";
    public const string OverBudget = "Main-ReparoIf_1";
    public const string Escalate = "Main-ReparoTask_4";
    public const string Approve = "Main-ReparoTask_5";

    public static readonly BlockDefinition Definition = Blocks.Sequence(
        Process,
        "Approve the spending requests",
        Blocks.Sequence("Main-ReparoActivity_1", "Open the requests", Blocks.Task(OpenList, "Open the list")),
        Blocks.ForEach(
            Requests,
            "Each request",
            "requests",
            "request",
            Blocks.Sequence(
                Review,
                "Review the request",
                Blocks.Task(OpenRequest, "Open the request"),
                Blocks.ForEach(Lines, "Each line", "lines", "line", Blocks.Task(CheckLine, "Check the line")),
                Blocks.If(OverBudget, "Over budget?", new[] { Blocks.Task(Escalate, "Escalate") }, new[] { Blocks.Task(Approve, "Approve") }))));
}
