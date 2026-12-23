using Reparo.UiPathBridge.Core;

const string Usage = "Usage: reparo-retrofit <project folder> [file.xaml ...] [--out <folder>]";

var named = args.ToList();
string? output = null;
var option = named.IndexOf("--out");
if (option >= 0 && option + 1 < named.Count)
{
    output = named[option + 1];
    named.RemoveRange(option, 2);
}

if (named.Count == 0 || named.Any(argument => argument.StartsWith("--", StringComparison.Ordinal)))
{
    Console.Error.WriteLine(Usage);
    return 2;
}

if (!File.Exists(Path.Combine(named[0], "project.json")))
{
    Console.Error.WriteLine($"'{named[0]}' is not the folder of a UiPath project: it has no project.json.");
    return 2;
}

var files = ProjectRetrofit.Run(named[0], named.Skip(1).ToList(), output);
foreach (var file in files)
{
    Console.WriteLine($"{file.Path} -> {file.Copy ?? "no copy"}");
    foreach (var line in file.Report)
    {
        Console.WriteLine($"  {line.Code} {WordFor(line.Ask),-7} {line.Message}");
    }

    Console.WriteLine();
}

return files.Any(file => file.Copy is not null) ? 0 : 1;

static string WordFor(RetrofitAsk ask) => ask switch
{
    RetrofitAsk.Refused => "REFUSED",
    RetrofitAsk.Rebuild => "REBUILD",
    RetrofitAsk.Check => "CHECK",
    RetrofitAsk.Fill => "FILL",
    RetrofitAsk.Done => "DONE",
};
