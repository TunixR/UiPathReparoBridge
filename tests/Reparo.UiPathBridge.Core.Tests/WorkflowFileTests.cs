namespace Reparo.UiPathBridge.Core.Tests;

public class WorkflowFileTests
{
    [Theory]
    [InlineData("Main.xaml", "Main-ReparoEvent_5")]
    [InlineData(@"Framework\Process.xaml", "Framework_x002F_Process-ReparoEvent_5")]
    [InlineData("Año 1.v2.xaml", "Año_x0020_1.v2-ReparoEvent_5")]
    [InlineData("2nd (draft).xaml", "_x0032_nd_x0020__x0028_draft_x0029_-ReparoEvent_5")]
    public void ABlocksIdIsTheFilesStemAndTheBlocksIdRef(string file, string id) =>
        Assert.Equal(id, new WorkflowFile(@"C:\project", file).IdOf("ReparoEvent_5"));

    [Fact]
    public void AFileInvokedByItsFullPathHasTheIdsOfItsPathInTheProject()
    {
        var project = Path.GetTempPath();

        var file = new WorkflowFile(project, Path.Combine(project, "Framework", "Process.xaml"));

        Assert.Equal("Framework_x002F_Process-ReparoEvent_5", file.IdOf("ReparoEvent_5"));
    }
}
