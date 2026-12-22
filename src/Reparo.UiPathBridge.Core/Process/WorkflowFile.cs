using System.Xml;

namespace Reparo.UiPathBridge.Core;

public sealed class WorkflowFile
{
    private readonly string projectDirectory;
    private readonly string stem;

    public WorkflowFile(string projectDirectory, string path)
    {
        this.projectDirectory = projectDirectory;
        // UiPath gives the path as the Invoke Workflow File wrote it, which may be the full one.
        FullPath = Path.Combine(projectDirectory, path);
        var pathInProject = Path.GetRelativePath(projectDirectory, FullPath);
        stem = XmlConvert.EncodeLocalName(Path.ChangeExtension(pathInProject, null).Replace('\\', '/'))!;
    }

    internal string FullPath { get; }

    public string IdOf(string idRef) => $"{stem}-{idRef}";

    /// <summary>What the block ids of a file that this one invokes start with.</summary>
    public string StemOf(string invoked) => new WorkflowFile(projectDirectory, invoked.Trim()).stem;
}
