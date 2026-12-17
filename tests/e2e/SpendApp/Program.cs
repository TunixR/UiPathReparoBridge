namespace SpendApp;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var title = args.SkipWhile(arg => arg != "--title").ElementAtOrDefault(1) ?? "Spending requests";
        Application.Run(new SpendingForm(title, changedUi: args.Contains("--changed-ui"), slow: args.Contains("--slow"), decision: args.Contains("--decision"), list: args.Contains("--list"), pin: args.Contains("--pin")));
    }
}
