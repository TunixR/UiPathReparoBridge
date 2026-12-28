using System.Activities;
using System.Activities.Core.Presentation;
using System.Activities.Presentation;
using System.Activities.Presentation.Model;
using System.Activities.Presentation.Services;
using System.Activities.Presentation.View;
using System.Collections.Concurrent;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using UiPath.Studio.Activities.Api;

namespace Reparo.UiPathBridge.Activities.Tests;

/// <summary>A workflow file open in the designer engine Studio uses, in a window nobody sees.</summary>
internal sealed class OpenWorkflow
{
    // The engine makes one WPF application for the whole process, and only the thread that made it can use it.
    private static readonly Lazy<Dispatcher> Studio = new(() =>
    {
        var started = new BlockingCollection<Dispatcher>();
        var thread = new Thread(() =>
        {
            new DesignerMetadata().Register();
            started.Add(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        })
        { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return started.Take();
    });

    private readonly WorkflowDesigner designer = new();
    private readonly Window window;

    private OpenWorkflow(object root, IWorkflowDesignApi? api)
    {
        if (api is not null)
        {
            designer.Context.Services.Publish(api);
        }

        designer.Load(root);
        window = new Window { Width = 1600, Height = 1200, ShowInTaskbar = false, Content = designer.View };
        window.Show();
        Settle();
    }

    public string Xaml
    {
        get
        {
            designer.Flush();
            return designer.Text;
        }
    }

    public static void Open(object root, Action<OpenWorkflow> use, IWorkflowDesignApi? api = null)
    {
        Studio.Value.Invoke(() =>
        {
            var opened = new OpenWorkflow(root, api);
            try
            {
                use(opened);
            }
            finally
            {
                opened.window.Close();
            }
        });
    }

    public ModelItem Item(Activity activity) =>
        designer.Context.Services.GetService<ModelService>().Find(Root, typeof(Activity)).Single(item => item.GetCurrentValue() == activity);

    public ModelItem New(Activity activity) => ModelFactory.CreateItem(designer.Context, activity);

    /// <summary>Drops from the Activities panel at that height of the zone, or its middle, if what is there takes it.</summary>
    public void Drop(Type fromPanel, FrameworkElement zone, double? height = null)
    {
        var under = window.InputHitTest(zone.TranslatePoint(new Point(zone.ActualWidth / 2, height ?? zone.ActualHeight / 2), window));
        var data = new DataObject(DragDropHelper.WorkflowItemTypeNameFormat, fromPanel.AssemblyQualifiedName!);
        if (Raise(DragDrop.DragOverEvent).Effects != DragDropEffects.None)
        {
            Change(() => Raise(DragDrop.DropEvent));
        }

        DragEventArgs Raise(RoutedEvent moved)
        {
            // WPF has no public way to make one.
            var drag = (DragEventArgs)Activator.CreateInstance(
                typeof(DragEventArgs), BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { data, DragDropKeyStates.None, DragDropEffects.Copy, under, default(Point) }, null)!;
            drag.RoutedEvent = moved;
            under.RaiseEvent(drag);
            return drag;
        }
    }

    public void Click(Activity activity, string button) =>
        Change(() => Shown<Button>(activity).First(shown => (string)shown.Content == button).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)));

    public void Change(Action change)
    {
        change();
        Settle();
    }

    public void Undo() => Change(() => designer.Context.Services.GetService<UndoEngine>().Undo());

    /// <summary>What the block itself shows, leaving out the blocks and UiPath activities inside it.</summary>
    public IEnumerable<T> Shown<T>(Activity activity)
        where T : DependencyObject =>
        Within<T>(DesignerOf(activity), part => part is not ActivityDesigner);

    public IEnumerable<string> Badges(ReparoBlock block) => Shown<Badge>(block).Select(badge => badge.Text);

    /// <summary>The colour an icon is drawn in, leaving out details of another colour on top.</summary>
    public Color IconColor(ReparoBlock block)
    {
        var shapes = ((DrawingGroup)DesignerOf(block).Icon.Drawing).Children.Cast<GeometryDrawing>();
        return shapes.Select(shape => (SolidColorBrush)(shape.Brush ?? shape.Pen.Brush)).First(brush => brush.Color.A > 0).Color;
    }

    public ModelItem Root => designer.Context.Services.GetService<ModelService>().Root;

    private ActivityDesigner DesignerOf(Activity activity) =>
        Within<ActivityDesigner>(designer.View, _ => true).Single(shown => shown.ModelItem.GetCurrentValue() == activity);

    private static IEnumerable<T> Within<T>(DependencyObject parent, Func<DependencyObject, bool> enter)
        where T : DependencyObject =>
        Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent))
            .Select(index => VisualTreeHelper.GetChild(parent, index))
            .Where(enter)
            .SelectMany(child => Within<T>(child, enter).Prepend(child as T).OfType<T>());

    private void Settle() => designer.View.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
}
