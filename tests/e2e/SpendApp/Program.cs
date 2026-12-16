namespace SpendApp;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.Run(new SpendingForm(changedUi: args.Contains("--changed-ui"), slow: args.Contains("--slow"), decision: args.Contains("--decision"), list: args.Contains("--list")));
    }
}
