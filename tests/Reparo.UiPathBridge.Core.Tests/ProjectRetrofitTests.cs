using System.Xml.Linq;

namespace Reparo.UiPathBridge.Core.Tests;

public sealed class ProjectRetrofitTests : IDisposable
{
    private const string Namespaces = @"xmlns='http://schemas.microsoft.com/netfx/2009/xaml/activities' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        xmlns:sap2010='http://schemas.microsoft.com/netfx/2010/xaml/activities/presentation' xmlns:ui='http://schemas.uipath.com/workflow/activities' xmlns:uix='http://schemas.uipath.com/workflow/activities/uix'";

    private const string Click = "<uix:NClick sap2010:WorkflowViewState.IdRef='NClick_1' DisplayName='Approve' Text='two&#xA;lines'><uix:NClick.Target><uix:TargetAnchorable /></uix:NClick.Target></uix:NClick>";
    private const string WithUi = $"<Activity {Namespaces}>{Click}</Activity>";
    private const string WithoutUi = $"<Activity {Namespaces}><ui:LogMessage sap2010:WorkflowViewState.IdRef='LogMessage_1' /></Activity>";

    private readonly string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    private string Project => Path.Combine(folder, "Spending");

    private string Output => Path.Combine(folder, "Spending.retrofit");

    [Fact]
    public void EachFileGetsACopyInAFolderNextToTheProject()
    {
        Write("Main.xaml", WithUi);
        Write("Steps/Sign.xaml", WithUi);
        Write(".local/Cached.xaml", WithUi);

        var files = ProjectRetrofit.Run(Project, Array.Empty<string>());

        Assert.Equal(new[] { "Main.xaml", InFolder("Steps", "Sign.xaml") }, files.Select(file => file.Path));
        Assert.Equal(new[] { Path.Combine(Output, "Main.xaml"), Path.Combine(Output, "Steps", "Sign.xaml") }, files.Select(file => file.Copy));
        Assert.Equal(WithUi, Read(Project, "Main.xaml"));
        Assert.Equal("two\nlines", Copy("Main.xaml").Descendants().Attributes("Text").Single().Value);
        Assert.Equal("Main", (string?)Copy("Main.xaml").Elements().Single().Attribute("DisplayName"));
    }

    [Theory]
    [InlineData("Framework/Process.xaml")]
    [InlineData("Process.xaml")]
    public void OnlyProcessXamlIsChangedInAReFrameworkProjectUnlessOtherFilesAreNamed(string process)
    {
        Write("Main.xaml", WithUi);
        Write(process, WithUi);
        Write("Framework/SetTransactionStatus.xaml", WithUi);

        Assert.Equal(InFolder(process.Split('/')), Assert.Single(ProjectRetrofit.Run(Project, Array.Empty<string>())).Path);
        Assert.Equal("Main.xaml", Assert.Single(ProjectRetrofit.Run(Project, new[] { "Main.xaml" })).Path);
    }

    [Theory]
    [InlineData("Spending.retrofit")]
    [InlineData("Spending")]
    public void AFileThatIsThereAlreadyIsNeverOverwritten(string output)
    {
        Write("Main.xaml", WithUi);
        var there = Path.Combine(Directory.CreateDirectory(Path.Combine(folder, output)).FullName, "Main.xaml");
        File.WriteAllText(there, WithUi);

        var refused = Assert.Single(ProjectRetrofit.Run(Project, Array.Empty<string>(), Path.Combine(folder, output)));

        Assert.Equal("RP-RET-003", Assert.Single(refused.Report).Code);
        Assert.Equal(WithUi, File.ReadAllText(there));
    }

    [Fact]
    public void AFileThatCannotBeReadIsRefused()
    {
        Write("Broken.xaml", "<Activity");
        Write("Main.xaml", WithUi);

        AssertRefused("RP-RET-001", "Broken.xaml");
        AssertRefused("RP-RET-001", "Missing.xaml");
    }

    [Fact]
    public void AFileOutsideTheProjectIsRefused()
    {
        Write("Main.xaml", WithUi);
        File.WriteAllText(Path.Combine(folder, "Other.xaml"), WithUi);

        AssertRefused("RP-RET-002", "../Other.xaml");
    }

    [Theory]
    [InlineData("Sign.xaml", WithUi, new string[0], "True")]
    [InlineData("Sign.xaml", WithUi, new[] { "Main.xaml" }, "False")]
    [InlineData("Sign.xaml", WithoutUi, new string[0], "False")]
    [InlineData("Sign.xaml", $"<Activity {Namespaces}><ReparoProcess /></Activity>", new[] { "Main.xaml" }, "True")]
    [InlineData(@"Steps\Sign.xaml", WithUi, new string[0], "True")]
    public void AnInvokeIsInstrumentedWhenItsFileHoldsAReparoProcessOrWill(string invoked, string content, string[] named, string instrumented)
    {
        Write("Main.xaml", $"<Activity {Namespaces}><Sequence sap2010:WorkflowViewState.IdRef='Sequence_1'>{Click}<ui:InvokeWorkflowFile sap2010:WorkflowViewState.IdRef='InvokeWorkflowFile_1' WorkflowFileName='{invoked}' /></Sequence></Activity>");
        Write(invoked.Replace('\\', '/'), content);

        ProjectRetrofit.Run(Project, named);

        Assert.Equal(instrumented, Copy("Main.xaml").Descendants().Attributes("Instrumented").Single().Value);
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private void AssertRefused(string code, string file)
    {
        var refused = Assert.Single(ProjectRetrofit.Run(Project, new[] { file }));

        Assert.Null(refused.Copy);
        Assert.Equal((code, RetrofitAsk.Refused), Assert.Single(refused.Report.Select(line => (line.Code, line.Ask))));
    }

    private void Write(string file, string content)
    {
        var path = Path.Combine(Project, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private static string InFolder(params string[] parts) => Path.Combine(parts);

    private static string Read(string root, string file) => File.ReadAllText(Path.Combine(root, file));

    private XElement Copy(string file) => XElement.Load(Path.Combine(Output, file));
}
