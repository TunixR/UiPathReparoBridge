// PROTOTYPE for ReparoHome#84: throwaway, never merged.
// reparo-retrofit <project folder> [file.xaml ...] [--out <folder>]
// Retrofits the named workflow files (all of the project's, when none is named), writes each result under --out
// (default: next to the file, as <name>.retrofit.xaml) and prints the report. It never overwrites the author's file.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Reparo.UiPathBridge.Retrofit;

var argv = args.ToList();
string outDir = null;
var o = argv.IndexOf("--out");
if (o >= 0) { outDir = argv[o + 1]; argv.RemoveRange(o, 2); }
if (argv.Count == 0) { Console.Error.WriteLine("usage: reparo-retrofit <project folder> [file.xaml ...] [--out <folder>]"); return 2; }
var project = Path.GetFullPath(argv[0]);
var files = argv.Skip(1).Select(f => Path.GetFullPath(Path.Combine(project, f))).ToList();
if (files.Count == 0)
    files = Directory.GetFiles(project, "*.xaml", SearchOption.AllDirectories)
        .Where(f => !Regex.IsMatch(Path.GetRelativePath(project, f), @"^(\.|bin|obj|\.local|\.settings|\.objects)[\\/]") && !f.EndsWith(".retrofit.xaml")).ToList();

// A REFramework project: only Framework\Process.xaml, unless the author names other files (ReparoHome#50).
var reframework = File.Exists(Path.Combine(project, "Framework", "Process.xaml")) && File.Exists(Path.Combine(project, "Framework", "SetTransactionStatus.xaml"));
if (reframework && argv.Count == 1)
{
    files = new List<string> { Path.Combine(project, "Framework", "Process.xaml") };
    Console.WriteLine("REFramework project: retrofitting Framework\\Process.xaml only. Name other files to opt them in.");
}

// An invoked file will hold a Reparo Process if it already does, or if this run retrofits it.
var retrofitting = new HashSet<string>(files.Where(f => !Retrofitter.Apply(XDocument.Load(f), f, _ => null).Refused), StringComparer.OrdinalIgnoreCase);
bool? HasProcess(string relative)
{
    var f = Path.GetFullPath(Path.Combine(project, relative.Replace('\\', Path.DirectorySeparatorChar)));
    if (retrofitting.Contains(f)) return true;
    return File.Exists(f) ? Regex.IsMatch(File.ReadAllText(f), @"<\w+:ReparoProcess[\s>]") : null;
}

var failed = 0;
foreach (var f in files)
{
    var rel = Path.GetRelativePath(project, f);
    var doc = XDocument.Load(f, LoadOptions.None);
    var report = Retrofitter.Apply(doc, rel, HasProcess);
    Console.WriteLine($"== {rel}");
    Console.WriteLine(report);
    if (report.Refused) { failed++; continue; }
    var target = outDir == null ? Path.ChangeExtension(f, ".retrofit.xaml") : Path.Combine(outDir, rel);
    Directory.CreateDirectory(Path.GetDirectoryName(target));
    using (var w = XmlWriter.Create(target, new XmlWriterSettings { Indent = true, OmitXmlDeclaration = true, NewLineOnAttributes = false }))
        doc.Save(w);
    Console.WriteLine($"-> {target}");
}
return failed == files.Count && failed > 0 ? 1 : 0;
