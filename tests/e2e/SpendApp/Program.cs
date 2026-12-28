namespace SpendApp;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var title = ValueOf("--title") ?? "Spending requests";
        Application.Run(new SpendingForm(title, changedUi: args.Contains("--changed-ui"), slow: args.Contains("--slow"), decision: args.Contains("--decision"), list: args.Contains("--list"), pin: args.Contains("--pin"), behindSearch: ValueOf("--behind-search")));

        string? ValueOf(string option) => args.SkipWhile(arg => arg != option).ElementAtOrDefault(1);
    }
}
