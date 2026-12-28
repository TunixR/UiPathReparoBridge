using System.Activities;
using System.Activities.Presentation.Model;
using System.Activities.Statements;
using System.Activities.XamlIntegration;
using System.Windows;
using System.Windows.Controls;
using System.Xaml;
using System.Xml.Linq;
using Microsoft.VisualBasic.Activities;
using NSubstitute;
using Reparo.UiPathBridge.Core;
using UiPath.Core.Activities;
using UiPath.Studio.Activities.Api;
using UiPath.Studio.Activities.Api.Wizards;

namespace Reparo.UiPathBridge.Activities.Tests;

[Collection(InStudio.Name)]
public sealed class RetrofitWizardTests : IDisposable
{
    private readonly IWorkflowDesignApi api = Substitute.For<IWorkflowDesignApi>();
    private readonly string project = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())).FullName;
    private WizardDefinition button = new();

    public RetrofitWizardTests()
    {
        api.HasFeature(DesignFeatureKeys.WizardsV5).Returns(true);
        api.ProjectPropertiesService.GetProjectDirectory().Returns(project);
        api.Wizards.When(wizards => wizards.Register(Arg.Any<WizardCollection>()))
            .Do(call => button = Assert.Single(call.Arg<WizardCollection>().WizardDefinitions));
        new RetrofitWizard().Initialize(api);
    }

    public void Dispose() => Directory.Delete(project, recursive: true);

    [Fact]
    public void TheOpenFileGetsWhatTheCommandLineWritesAndOneUndoTakesItBack()
    {
        File.WriteAllText(Path.Combine(project, "SignOut.xaml"), "<Sequence xmlns:r='clr-namespace:Reparo.UiPathBridge.Activities;assembly=Reparo.UiPathBridge.Activities'><r:ReparoProcess /></Sequence>");
        var main = new ActivityBuilder
        {
            Name = "Approve",
            Implementation = new Sequence
            {
                Variables = { new Variable<string>("request", "104") },
                Activities =
                {
                    new WriteLine { Text = new VisualBasicValue<string>("request") },
                    new SetValue { DisplayName = "Type the reason", Target = new Target { Selector = "<wnd title='Reason' />" } },
                    InvokeWorkflowFile.Of("SignOut.xaml"),
                },
            },
        };

        var path = Path.Combine(project, "Approve.xaml");
        OpenWorkflow.Open(main, studio => File.WriteAllText(path, studio.Xaml));

        OpenWorkflow.Open(Load(path), studio =>
        {
            var before = studio.Xaml;

            var report = AddBlocks(studio);

            var written = Assert.Single(ProjectRetrofit.Run(project, new[] { "Approve.xaml" }, Path.Combine(project, "copies")));
            Assert.Equal(written.Report.Select(line => line.ToString()), report);
            var copy = Load(written.Copy!);
            copy.Implementation = new Sequence { Activities = { copy.Implementation } };
            OpenWorkflow.Open(copy, retrofitted => Assert.Equal(WithoutLayout(retrofitted), WithoutLayout(studio)));

            studio.Undo();

            Assert.Equal(before, studio.Xaml);
        });
    }

    [Fact]
    public void ARefusedFileStaysAsItWas()
    {
        OpenWorkflow.Open(new ActivityBuilder { Name = "Main", Implementation = new WriteLine() }, studio =>
        {
            var before = studio.Xaml;

            var report = AddBlocks(studio);

            Assert.StartsWith("RP-RET-006 REFUSED ", Assert.Single(report), StringComparison.Ordinal);
            Assert.Equal(before, studio.Xaml);
        });
    }

    private static ActivityBuilder Load(string path)
    {
        using var file = File.OpenRead(path);
        return (ActivityBuilder)XamlServices.Load(ActivityXamlServices.CreateBuilderReader(new XamlXmlReader(file)));
    }

    private static string WithoutLayout(OpenWorkflow studio)
    {
        var file = XElement.Parse(studio.Xaml);
        file.Descendants().Where(element => IsLayout(element.Name)).Remove();
        file.DescendantsAndSelf().Attributes().Where(attribute => IsLayout(attribute.Name)).Remove();
        return file.ToString();

        bool IsLayout(XName name) => name.NamespaceName.Contains("/xaml/activities/", StringComparison.Ordinal);
    }

    private string[] AddBlocks(OpenWorkflow studio)
    {
        var wizard = Substitute.For<IWizardExecutionContext>();
        wizard.GetInsertionContainer().Returns(studio.Root);
#pragma warning disable CS0618
        studio.Change(() =>
        {
            var before = studio.Xaml;
            Assert.False(button.Wizard.RunWizardWithContainerAsync(wizard).Result);
            Assert.Equal(before, studio.Xaml);
        });
#pragma warning restore CS0618

        var report = Application.Current.Windows.OfType<Window>().Single(window => window.Title == button.DisplayName);
        report.Close();
        return ((TextBox)report.Content).Text.Split(Environment.NewLine);
    }
}
