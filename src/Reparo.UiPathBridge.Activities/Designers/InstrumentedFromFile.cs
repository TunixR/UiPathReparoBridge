using System.Activities.Presentation;
using System.Activities.Presentation.Model;
using System.Activities.Presentation.Services;
using Reparo.UiPathBridge.Core;
using UiPath.Studio.Activities.Api;

namespace Reparo.UiPathBridge.Activities;

internal sealed class InstrumentedFromFile
{
    private readonly EditingContext openFile;

    private InstrumentedFromFile(EditingContext openFile)
    {
        this.openFile = openFile;
        openFile.Services.GetService<ModelService>().ModelChanged += ModelChanged;
    }

    /// <summary>Sets Instrumented, from now on, whenever the file a Reparo Subprocess invokes changes.</summary>
    public static void Follow(EditingContext openFile)
    {
        // One for the whole file: the author may open an invoke by itself, and no Reparo Subprocess is on the canvas then.
        if (!openFile.Services.Contains<InstrumentedFromFile>())
        {
            openFile.Services.Publish(new InstrumentedFromFile(openFile));
        }
    }

    // Setting it while the change is still being reported puts both in one Undo.
    private void ModelChanged(object? sender, ModelChangedEventArgs change)
    {
        if (openFile.Services.GetService<UndoEngine>().IsUndoRedoInProgress || SubprocessWhoseFileChanged(change.ModelChangeInfo) is not { } changed)
        {
            return;
        }

        var subprocess = (ReparoSubprocess)changed.GetCurrentValue();
        if (subprocess.WrittenPath is { } path && Invoked(path).HoldsReparoProcess() is { } instrumented && instrumented != subprocess.Instrumented)
        {
            changed.Properties[nameof(ReparoSubprocess.Instrumented)].SetValue(instrumented);
        }
    }

    private WorkflowFile Invoked(string path) =>
        new(openFile.Services.GetService<IWorkflowDesignApi>().ProjectPropertiesService.GetProjectDirectory(), path.Trim());

    private static ModelItem? SubprocessWhoseFileChanged(ModelChangeInfo change)
    {
        if (change.Subject.ItemType == typeof(ReparoSubprocess))
        {
            return change.PropertyName == nameof(ReparoSubprocess.Body) ? change.Subject : null;
        }

        // UiPath's designer renames the invoke when the author only opens the file.
        var (changed, property) = (change.Subject, change.PropertyName);
        while (changed is not null && property != UiPathActivities.WorkflowFileName)
        {
            (changed, property) = (changed.Parent, changed.Source?.Name);
        }

        return changed?.Parent is { } holder && holder.ItemType == typeof(ReparoSubprocess) ? holder : null;
    }
}
