using System.Globalization;

namespace Reparo.UiPathBridge.Core;

/// <summary>What a report line asks of the author, in the order a report shows them.</summary>
public enum RetrofitAsk
{
    Refused,
    Rebuild,
    Check,
    Fill,
    Done,
}

public sealed record RetrofitLine(string Code, RetrofitAsk Ask, string Message)
{
    public override string ToString() => $"{Code} {WordFor(Ask),-7} {Message}";

    private static string WordFor(RetrofitAsk ask) => ask switch
    {
        RetrofitAsk.Refused => "REFUSED",
        RetrofitAsk.Rebuild => "REBUILD",
        RetrofitAsk.Check => "CHECK",
        RetrofitAsk.Fill => "FILL",
        RetrofitAsk.Done => "DONE",
    };
}

internal sealed record RetrofitNote(string Code, RetrofitAsk Ask, string Message)
{
    public static readonly RetrofitNote Unreadable = new("RP-RET-001", RetrofitAsk.Refused, "The file can't be read as a workflow file: {0}.");
    public static readonly RetrofitNote OutsideProject = new("RP-RET-002", RetrofitAsk.Refused, "The file is outside the project's folder.");
    public static readonly RetrofitNote WouldOverwrite = new("RP-RET-003", RetrofitAsk.Refused, "'{0}' is there already, and is never overwritten. Move it away, or name another folder with --out.");
    public static readonly RetrofitNote HasBlocks = new("RP-RET-004", RetrofitAsk.Refused, "The file already has Reparo blocks. Go on with it by hand.");
    public static readonly RetrofitNote RootIsADiagram = new("RP-RET-005", RetrofitAsk.Refused, "The file starts with a {0}, which no Reparo block can replace. Rebuild it with Sequences, Ifs and loops first.");
    public static readonly RetrofitNote NoUiActivity = new("RP-RET-006", RetrofitAsk.Refused, "The file has no UiPath UI activity, so Reparo has nothing to repair in it.");
    public static readonly RetrofitNote NoBlockForIt = new("RP-RET-007", RetrofitAsk.Rebuild, "No Reparo block can do what '{0}' ({1}) does, so it stays as it was. Studio marks it until you rebuild it.");
    public static readonly RetrofitNote EmptyScope = new("RP-RET-008", RetrofitAsk.Rebuild, "'{0}' ({1}) has nothing to put in Reparo blocks, so it stays as it was. Studio marks it until you remove or fill it.");
    public static readonly RetrofitNote JumpLeftBehind = new("RP-RET-009", RetrofitAsk.Rebuild, "'{0}' is in '{1}', which stays as it was, so it can't leave the Reparo loop around it. Studio marks it until you rebuild that part.");
    public static readonly RetrofitNote RecoverableOff = new("RP-RET-010", RetrofitAsk.Check, "'{0}' ({1}) is around more than one Reparo Task can hold, so it stays around Reparo Activities. Recoverable is off in them, so that it still acts on a failure. To have Reparo repair them, turn Recoverable on: '{0}' then acts only when Reparo gives up.");
    public static readonly RetrofitNote Renamed = new("RP-RET-011", RetrofitAsk.Check, "Variable '{0}' of '{2}' is now '{1}', in its expressions too, because Reparo Process has another '{0}'.");
    public static readonly RetrofitNote SettingDropped = new("RP-RET-012", RetrofitAsk.Check, "'{0}' had {1} set, which its Reparo block doesn't have.");
    public static readonly RetrofitNote PathIsAnExpression = new("RP-RET-013", RetrofitAsk.Check, "The path '{0}' invokes is an expression, so Instrumented is off. Turn it on if the file has a Reparo Process.");
    public static readonly RetrofitNote SecureString = new("RP-RET-014", RetrofitAsk.Check, "Variable '{0}' is a SecureString on Reparo Process, and a repair may continue the run where it is empty. Get the secret again in each Reparo Task that uses it: {1}.");
    public static readonly RetrofitNote ContinueOnError = new("RP-RET-015", RetrofitAsk.Check, "'{0}' has ContinueOnError on, so Reparo may never see it fail. It stays on: turn it off where a failure matters.");
    public static readonly RetrofitNote Names = new("RP-RET-016", RetrofitAsk.Fill, "Name each Reparo Activity and Reparo Task for what it does. {0} made-up names end in '(retrofit)'.");
    public static readonly RetrofitNote Recoverable = new("RP-RET-017", RetrofitAsk.Fill, "Turn Recoverable off where Reparo must not act, such as after a payment.");
    public static readonly RetrofitNote Secret = new("RP-RET-018", RetrofitAsk.Fill, "Turn Secret on for each Reparo Task that shows or types what Reparo must not get. {0}");
    public static readonly RetrofitNote Arguments = new("RP-RET-019", RetrofitAsk.Fill, "Reparo never gets an argument: {0}. If it should see one, add a Variable to Reparo Process that starts with its value.");
    public static readonly RetrofitNote Blocks = new("RP-RET-020", RetrofitAsk.Done, "Reparo Process '{0}' has {1}.");
    public static readonly RetrofitNote SequenceOpened = new("RP-RET-021", RetrofitAsk.Done, "Sequence '{0}' is gone, because it held a scope that goes around Reparo Activities. What it held is where it was.");
    public static readonly RetrofitNote SetAtTheStart = new("RP-RET-022", RetrofitAsk.Done, "Variable '{0}' is now on Reparo Process. An Assign gives it its first value each time '{1}' starts.");
    public static readonly RetrofitNote Shared = new("RP-RET-023", RetrofitAsk.Done, "Variable '{0}' of '{1}' is now the one of the same name and type on Reparo Process.");
    public static readonly RetrofitNote ListVariable = new("RP-RET-024", RetrofitAsk.Done, "'{0}' goes over the new Variable '{1}', which an Assign fills just before it.");
    public static readonly RetrofitNote PassesCounted = new("RP-RET-025", RetrofitAsk.Done, "Assigns count the passes of '{0}' in '{1}', as its CurrentIndex did.");
    public static readonly RetrofitNote RowsUnseen = new("RP-RET-026", RetrofitAsk.Check, "'{0}' goes over rows, in Variables '{1}' and '{2}', which Reparo can't see or change. If it needs to know the row, put what tells it apart in a Variable of its own.");
}

internal sealed class RetrofitReport
{
    private readonly List<RetrofitLine> lines = new();

    public IReadOnlyList<RetrofitLine> Lines => lines.OrderBy(line => line.Ask).ToList();

    public static RetrofitLine Line(RetrofitNote note, params object[] details) =>
        new(note.Code, note.Ask, string.Format(CultureInfo.InvariantCulture, note.Message, details));

    public void Add(RetrofitNote note, params object[] details) => lines.Add(Line(note, details));
}
