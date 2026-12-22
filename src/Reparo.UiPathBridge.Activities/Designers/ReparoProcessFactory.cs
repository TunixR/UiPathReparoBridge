using System.Activities.Presentation;
using System.ComponentModel;
using System.Windows;

namespace Reparo.UiPathBridge.Activities;

[DisplayName("Reparo Process")]
[Category("Reparo")]
[Description("Holds the whole process and its Variables. Reparo repairs the UI failures inside.")]
public sealed class ReparoProcessFactory : IActivityTemplateFactory<ReparoProcess>
{
    public ReparoProcess Create(DependencyObject? target, IDataObject? dataObject) =>
        new() { Body = { new ReparoActivity { Body = { new ReparoTask() } } } };
}
