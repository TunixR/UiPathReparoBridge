using System.Activities;
using System.Activities.Presentation.Model;
using System.Activities.Statements;
using System.Activities.XamlIntegration;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Xaml;
using System.Xml.Linq;
using Reparo.UiPathBridge.Core;
using UiPath.Studio.Activities.Api;
using UiPath.Studio.Activities.Api.Wizards;

namespace Reparo.UiPathBridge.Activities;

public sealed class RetrofitWizard : IRegisterWorkflowDesignApi
{
    private const string Title = "Add Reparo blocks";

    public void Initialize(IWorkflowDesignApi api)
    {
        if (!api.HasFeature(DesignFeatureKeys.WizardsV5))
        {
            return;
        }

        api.Wizards.Register(new WizardCollection
        {
            WizardDefinitions =
            {
                new WizardDefinition
                {
                    DisplayName = Title,
                    Tooltip = "Puts this file's UiPath activities in Reparo's blocks, and reports what is left to do. One Undo takes it back.",
                    MinimizeBeforeRun = false,
#pragma warning disable CS0618
                    Wizard = new WizardBase { RunWizardWithContainerAsync = wizard => AddBlocksOnceStudioIsIdle(wizard.GetInsertionContainer().Root, api) },
#pragma warning restore CS0618
                },
            },
        });
    }

    private static Task<bool> AddBlocksOnceStudioIsIdle(ModelItem file, IWorkflowDesignApi api)
    {
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => AddBlocks(file, api.ProjectPropertiesService.GetProjectDirectory()));
        return Task.FromResult(false);
    }

    private static void AddBlocks(ModelItem file, string project)
    {
        var open = (ActivityBuilder)file.GetCurrentValue();
        var (workflow, report) = Core.Retrofit.Of(Written(open), open.Name, HoldsReparoProcess);
        if (workflow is not null)
        {
            using var edit = file.BeginEdit(Title);
            file.Properties[nameof(ActivityBuilder.Implementation)].SetValue(new Sequence { Activities = { Loaded(workflow).Implementation } });
            edit.Complete();
        }

        Show(report);

        bool HoldsReparoProcess(string invoked) => new WorkflowFile(project, invoked).HoldsReparoProcess() == true;
    }

    private static XElement Written(ActivityBuilder workflow)
    {
        var written = new XDocument();
        using (var writer = written.CreateWriter())
        {
            XamlServices.Save(ActivityXamlServices.CreateBuilderWriter(new XamlXmlWriter(writer, new XamlSchemaContext())), workflow);
        }

        return written.Root!;
    }

    private static ActivityBuilder Loaded(XElement workflow)
    {
        using var reader = workflow.CreateReader();
        return (ActivityBuilder)XamlServices.Load(ActivityXamlServices.CreateBuilderReader(new XamlXmlReader(reader)));
    }

    private static void Show(IEnumerable<RetrofitLine> report)
    {
        new Window
        {
            Title = Title,
            Width = 900,
            Height = 560,
            Owner = Application.Current.MainWindow,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Topmost = true,
            Content = new TextBox { Text = string.Join(Environment.NewLine, report), IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
        }.Show();
    }
}
