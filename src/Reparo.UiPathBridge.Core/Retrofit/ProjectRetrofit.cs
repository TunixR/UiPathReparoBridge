using System.Xml;
using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core;

/// <summary>What became of one workflow file. The paths are in the project, and of the copy; no copy means it was refused.</summary>
public sealed record RetrofittedFile(string Path, string? Copy, IReadOnlyList<RetrofitLine> Report);

public static class ProjectRetrofit
{
    private const string Pattern = "*.xaml";
    private const string FrameworkProcess = "Process.xaml";
    private static readonly string FrameworkStatus = Path.Combine("Framework", "SetTransactionStatus.xaml");

    /// <summary>
    /// Writes copies of a project's workflow files with the blocks, and never over a file. With no file named, it takes
    /// each one, or only Process.xaml in a REFramework project.
    /// </summary>
    public static IReadOnlyList<RetrofittedFile> Run(string project, IReadOnlyCollection<string> named, string? output = null)
    {
        var from = Path.TrimEndingDirectorySeparator(Path.GetFullPath(project));
        var to = output is null ? $"{from}.retrofit" : Path.GetFullPath(output);
        var paths = named.Count > 0 ? named.Select(path => PathIn(from, path)).Distinct() : FilesOf(from);
        // Whether an invoked file gets a Reparo Process is known only once each file has been looked at.
        var files = paths.Select(path => (Path: path, Workflow: Read(from, to, path, out var refusal), Refusal: refusal)).ToList();
        var retrofitted = files
            .Where(file => file.Workflow is not null && !Retrofit.Refuses(file.Workflow))
            .Select(file => file.Path)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return files.Select(file => file.Workflow is null
            ? new RetrofittedFile(file.Path, null, new[] { file.Refusal! })
            : Written(Path.Combine(to, file.Path), file.Path, Retrofit.Of(file.Workflow, NameOf(file.Path), WillHoldAReparoProcess))).ToList();

        bool WillHoldAReparoProcess(string invoked)
        {
            var path = PathIn(from, invoked);
            return retrofitted.Contains(path) || new WorkflowFile(to, path).HoldsReparoProcess() == true || new WorkflowFile(from, path).HoldsReparoProcess() == true;
        }
    }

    private static IEnumerable<string> FilesOf(string project)
    {
        // Older versions of the template have Process.xaml at the root.
        var process = new[] { Path.Combine("Framework", FrameworkProcess), FrameworkProcess }.FirstOrDefault(file => File.Exists(Path.Combine(project, file)));
        if (process is not null && File.Exists(Path.Combine(project, FrameworkStatus)))
        {
            return new[] { process };
        }

        // Studio keeps its own files in folders that start with a dot.
        return Directory.EnumerateFiles(project, Pattern, SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(project, file))
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(part => part.StartsWith('.')))
            .OrderBy(file => file, StringComparer.OrdinalIgnoreCase);
    }

    private static string PathIn(string project, string path) =>
        Path.GetRelativePath(project, Path.GetFullPath(Path.Combine(project, path.Replace('\\', Path.DirectorySeparatorChar))));

    private static string NameOf(string path) => Path.GetFileNameWithoutExtension(path);

    private static XElement? Read(string from, string to, string path, out RetrofitLine? refusal)
    {
        var copy = Path.Combine(to, path);
        if (Path.IsPathRooted(path) || path.Split(Path.DirectorySeparatorChar)[0] == "..")
        {
            refusal = RetrofitReport.Line(RetrofitNote.OutsideProject);
            return null;
        }

        if (File.Exists(copy))
        {
            refusal = RetrofitReport.Line(RetrofitNote.WouldOverwrite, copy);
            return null;
        }

        try
        {
            refusal = null;
            return XElement.Load(Path.Combine(from, path));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or XmlException)
        {
            refusal = RetrofitReport.Line(RetrofitNote.Unreadable, exception is XmlException xml ? $"its XML is wrong at line {xml.LineNumber}" : exception.GetType().Name);
            return null;
        }
    }

    private static RetrofittedFile Written(string copy, string path, RetrofittedWorkflow retrofitted)
    {
        if (retrofitted.Workflow is not { } workflow)
        {
            return new(path, null, retrofitted.Report);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        using var file = new FileStream(copy, FileMode.CreateNew);
        // Entitize keeps a line break in the author's text as it was.
        using var writer = XmlWriter.Create(file, new() { Indent = true, OmitXmlDeclaration = true, NewLineHandling = NewLineHandling.Entitize });
        workflow.Save(writer);
        return new(path, copy, retrofitted.Report);
    }
}
