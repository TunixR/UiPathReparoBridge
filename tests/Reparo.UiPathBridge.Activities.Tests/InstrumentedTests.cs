using System.Activities;
using System.Activities.Expressions;
using System.Activities.Statements;
using NSubstitute;
using UiPath.Core.Activities;
using UiPath.Studio.Activities.Api;

namespace Reparo.UiPathBridge.Activities.Tests;

[Collection(InStudio.Name)]
public sealed class InstrumentedTests : IDisposable
{
    private const string WithAProcess = @"Shared\SignIn.xaml";
    private const string WithoutAProcess = "AttachReceipts.xaml";
    private const string Broken = "Broken.xaml";

    private readonly IWorkflowDesignApi api = Substitute.For<IWorkflowDesignApi>();
    private readonly string project = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())).FullName;

    public InstrumentedTests()
    {
        api.ProjectPropertiesService.GetProjectDirectory().Returns(project);
        Write(WithAProcess, "<Sequence xmlns:r='clr-namespace:Reparo.UiPathBridge.Activities;assembly=Reparo.UiPathBridge.Activities'><r:ReparoProcess /></Sequence>");
        Write(WithoutAProcess, "<Sequence DisplayName='ReparoProcess' />");
        Write(Broken, "<Sequence");
    }

    public void Dispose() => Directory.Delete(project, recursive: true);

    public static IEnumerable<object[]> Paths => new[]
    {
        new object[] { new Literal<string>(WithAProcess), false, true },
        new object[] { new Literal<string>(WithoutAProcess), true, false },
        new object[] { new Literal<string>(Broken), true, true },
        new object[] { new Literal<string>("Missing.xaml"), true, true },
        new object[] { new Written<string>("folder + \"SignIn.xaml\""), true, true },
    };

    [Theory]
    [MemberData(nameof(Paths))]
    public void ChoosingAFileSetsInstrumentedFromItAndOneUndoTakesBothBack(Activity<string> path, bool before, bool after)
    {
        var invoke = new InvokeWorkflowFile();
        var subprocess = new ReparoSubprocess { Instrumented = before, Body = invoke };
        Open(subprocess, studio =>
        {
            studio.Change(() => studio.Item(invoke).Properties["WorkflowFileName"].SetValue(new InArgument<string>(path)));

            Assert.Equal(after, subprocess.Instrumented);

            studio.Undo();

            Assert.Equal(before, subprocess.Instrumented);
            Assert.NotSame(path, invoke.WorkflowFileName?.Expression);
        });
    }

    [Fact]
    public void DroppingAnInvokeThatHasItsFileSetsInstrumented()
    {
        var subprocess = new ReparoSubprocess();
        Open(subprocess, studio =>
        {
            studio.Change(() => studio.Item(subprocess).Properties["Body"].SetValue(InvokeWorkflowFile.Of(WithAProcess)));

            Assert.True(subprocess.Instrumented);
        });
    }

    [Fact]
    public void OpeningOrEditingAnythingButTheFileLeavesInstrumentedAsWritten()
    {
        var invoke = InvokeWorkflowFile.Of(WithAProcess);
        var subprocess = new ReparoSubprocess { Body = invoke };
        Open(subprocess, studio =>
        {
            studio.Change(() => studio.Item(subprocess).Properties["DisplayName"].SetValue("Sign in"));
            studio.Change(() => studio.Item(invoke).Properties["DisplayName"].SetValue("Sign in"));

            Assert.False(subprocess.Instrumented);
        });
    }

    private void Open(ReparoSubprocess subprocess, Action<OpenWorkflow> use) => OpenWorkflow.Open(new Sequence { Activities = { subprocess } }, use, api);

    private void Write(string file, string xaml)
    {
        var path = Path.Combine(project, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, xaml);
    }
}
