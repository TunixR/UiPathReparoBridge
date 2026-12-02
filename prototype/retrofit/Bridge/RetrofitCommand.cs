// PROTOTYPE for ReparoHome#84: throwaway, never merged.
// "Add Reparo blocks": a Studio wizard that retrofits the open workflow in place, with the same transform as the
// command-line tool. It serialises the open workflow, runs Retrofitter, loads the result back and, once Studio is idle,
// makes the Reparo Process the only child of the file's root Sequence in one editing scope, so a single Undo takes the
// retrofit back. The report shows in a window and is saved next to the file.
// Found on Studio 25.10 (ReparoHome#84): setting the builder's Implementation to the Reparo Process leaves an empty
// Sequence, so the root Sequence stays; and the canvas keeps showing Studio's empty insertion container until the file
// is closed and reopened, though the model, Save, Validate and Undo all see the retrofit.
using System;
using System.Activities;
using System.Activities.Presentation;
using System.Activities.Presentation.Model;
using System.Activities.Presentation.Services;
using System.Activities.XamlIntegration;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Xaml;
using System.Xml.Linq;
using Reparo.UiPathBridge.Retrofit;
using UiPath.Studio.Activities.Api;
using UiPath.Studio.Activities.Api.Wizards;

namespace Reparo.UiPathBridge
{
    static class RetrofitCommand
    {
        static Action<string> trace = _ => { };
        static IWorkflowDesignApi api;

        public static void Register(IWorkflowDesignApi studio, Action<string> t)
        {
            trace = t; api = studio;
            try
            {
                if (!studio.HasFeature(DesignFeatureKeys.Wizards)) { trace("retrofit: no Wizards feature"); return; }
                studio.Wizards.Register(new WizardCollection
                {
                    WizardDefinitions =
                    {
                        new WizardDefinition
                        {
                            DisplayName = "Add Reparo blocks",
                            Tooltip = "Wrap this workflow in the Bridge's blocks: a Reparo Process, an Activity per Sequence, an Event per UI activity. Undo takes it back.",
                            Wizard = new WizardBase { RunWizardWithContainerAsync = Run },
                        },
                    },
                });
                trace("retrofit: wizard registered");
            }
            catch (Exception e) { trace("retrofit: register failed " + e); }
        }

        static Task<bool> Run(IWizardExecutionContext ctx)
        {
            try
            {
                var container = ctx.GetInsertionContainer();
                var root = container?.Root;
                trace($"retrofit: container={container?.ItemType?.Name} root={root?.ItemType?.Name}");
                if (root?.GetCurrentValue() is not ActivityBuilder builder) { Show("Add Reparo blocks", "Open a XAML workflow file first."); return Task.FromResult(false); }

                var file = FileOf(root) ?? (builder.Name ?? "Workflow") + ".xaml";
                var project = SafeProjectDir();
                var xml = Save(builder);
                var doc = XDocument.Parse(xml);
                var report = Retrofitter.Apply(doc, Path.GetFileName(file), rel =>
                {
                    if (project == null) return null;
                    var f = Path.Combine(project, rel);
                    return File.Exists(f) ? System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(f), @"<\w+:ReparoProcess[\s>]") : null;
                });
                var impl0 = root.Properties["Implementation"].Value;
                trace($"retrofit: before impl={impl0?.ItemType?.Name} '{impl0?.Properties["DisplayName"]?.ComputedValue}' containerIsImpl={ReferenceEquals(impl0, container)} containerParent={container?.Parent?.ItemType?.Name}");
                if (!report.Refused)
                {
                    var retrofitted = Load(doc.ToString());
                    trace($"retrofit: loaded impl={retrofitted.Implementation?.GetType().FullName} '{retrofitted.Implementation?.DisplayName}'");
                    // Swap once Studio has finished its own wizard handling (it puts its insertion container at the selection).
                    Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        var impl1 = root.Properties["Implementation"].Value;
                        trace($"retrofit: deferred impl={impl1?.ItemType?.Name} '{impl1?.Properties["DisplayName"]?.ComputedValue}' sameAsBefore={ReferenceEquals(impl1, impl0)}");
                        // Setting the builder's Implementation to the Reparo Process leaves an empty Sequence in Studio 25.10
                        // (Studio swaps it out), so keep the root Sequence and make the Reparo Process its only child.
                        using (var scope = root.BeginEdit("Add Reparo blocks"))
                        {
                            var top = root.Properties["Implementation"].Value;
                            if (top?.ItemType == typeof(System.Activities.Statements.Sequence))
                            {
                                top.Properties["Variables"].Collection.Clear();
                                var acts = top.Properties["Activities"].Collection;
                                acts.Clear();
                                acts.Add(retrofitted.Implementation);
                            }
                            else root.Properties["Implementation"].SetValue(retrofitted.Implementation);
                            scope.Complete();
                        }
                        var first = root.Properties["Implementation"].Value?.Properties["Activities"]?.Collection?.FirstOrDefault();
                        trace($"retrofit: swapped, root's first child is {first?.ItemType?.Name} '{first?.Properties["DisplayName"]?.ComputedValue}'");
                    }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }
                var text = report.ToString();
                try { if (project != null) File.WriteAllText(Path.Combine(project, Path.GetFileNameWithoutExtension(file) + ".retrofit-report.txt"), text); } catch { }
                trace("retrofit: done\n" + text);
                Show(report.Refused ? "Add Reparo blocks: nothing changed" : "Add Reparo blocks: done (Undo takes it back)", text);
                // Studio inserts its insertion container (an empty Sequence) at the selection when a wizard returns true,
                // which here would replace the retrofitted root: return false so Studio drops it and keeps the swap.
                return Task.FromResult(false);
            }
            catch (Exception e)
            {
                trace("retrofit: failed " + e);
                Show("Add Reparo blocks failed", e.ToString());
                return Task.FromResult(false);
            }
        }

        static string SafeProjectDir() { try { return api?.ProjectPropertiesService?.GetProjectDirectory(); } catch { return null; } }

        static string FileOf(ModelItem root)
        {
            try { return root.GetEditingContext()?.Items.GetValue<WorkflowFileItem>()?.LoadedFile; } catch { return null; }
        }

        static string Save(ActivityBuilder builder)
        {
            var sb = new StringBuilder();
            using (var sw = new StringWriter(sb))
            using (var xw = ActivityXamlServices.CreateBuilderWriter(new XamlXmlWriter(sw, new XamlSchemaContext())))
                XamlServices.Save(xw, builder);
            return sb.ToString();
        }

        static ActivityBuilder Load(string xml)
        {
            using var sr = new StringReader(xml);
            var reader = ActivityXamlServices.CreateBuilderReader(new XamlXmlReader(sr, new XamlXmlReaderSettings { LocalAssembly = typeof(ReparoProcess).Assembly }));
            return (ActivityBuilder)XamlServices.Load(reader);
        }

        static void Show(string title, string text)
        {
            var box = new TextBox { Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 12 };
            new Window { Title = title, Content = box, Width = 900, Height = 560, WindowStartupLocation = WindowStartupLocation.CenterScreen, Owner = Application.Current?.MainWindow }.Show();
        }
    }
}
