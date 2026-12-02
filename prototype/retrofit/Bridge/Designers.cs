// PROTOTYPE for ReparoHome#83, extended for #84 (Reparo While, Reparo Switch): throwaway, never merged.
// WPF activity designers for the six Reparo blocks, built in code. Each one is a container like Studio's own
// Sequence, If and For Each, with a line of badges for the settings an author must see without opening Properties.
using System;
using System.Activities;
using System.Activities.Presentation;
using System.Activities.Presentation.Converters;
using System.Activities.Presentation.Metadata;
using System.Activities.Presentation.Model;
using System.Activities.Presentation.Services;
using System.Activities.Presentation.View;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace Reparo.UiPathBridge
{
    static class Icons
    {
        // Process blue, Activity teal, Event green, Subprocess violet, control flow grey.
        public static readonly Color Process = Color.FromRgb(0x1F, 0x5F, 0xBF), Activity = Color.FromRgb(0x0F, 0x86, 0x86),
            Event = Color.FromRgb(0x2E, 0x8B, 0x3E), Subprocess = Color.FromRgb(0x7A, 0x4F, 0xBF), Flow = Color.FromRgb(0x5A, 0x5A, 0x5A);

        public static DrawingBrush Make(string letter, Color c)
        {
            var g = new DrawingGroup();
            g.Children.Add(new GeometryDrawing(new SolidColorBrush(c), null, new RectangleGeometry(new Rect(0, 0, 16, 16), 3, 3)));
            var text = new FormattedText(letter, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), letter.Length > 1 ? 8 : 11, Brushes.White, 1.0);
            g.Children.Add(new GeometryDrawing(Brushes.White, null, text.BuildGeometry(new Point((16 - text.Width) / 2, (16 - text.Height) / 2))));
            g.Freeze();
            return new DrawingBrush(g);
        }
    }

    public abstract class ReparoDesigner : ActivityDesigner
    {
        protected readonly WrapPanel Badges = new() { Margin = new Thickness(0, 0, 0, 4) };
        protected readonly StackPanel Root = new();
        ModelService modelService;

        protected ReparoDesigner(string letter, Color color)
        {
            Icon = Icons.Make(letter, color);
            Root.Children.Add(Badges);
            Content = Root;
            Loaded += (_, _) => Hook();
            Unloaded += (_, _) => { if (modelService != null) modelService.ModelChanged -= OnModel; modelService = null; };
        }

        void Hook()
        {
            if (modelService == null && Context?.Services.GetService<ModelService>() is { } ms) { modelService = ms; ms.ModelChanged += OnModel; }
            Refresh();
        }

        void OnModel(object s, ModelChangedEventArgs e) => Dispatcher.BeginInvoke(new Action(Refresh));

        protected override void OnModelItemChanged(object newItem) { base.OnModelItemChanged(newItem); Refresh(); }

        void Refresh()
        {
            Badges.Children.Clear();
            if (ModelItem?.GetCurrentValue() is Activity a) AddBadges(a);
            Badges.Visibility = Badges.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        protected abstract void AddBadges(Activity a);

        protected internal void Badge(string text, Color c, string tip = null) =>
            Badges.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0x22, c.R, c.G, c.B)),
                BorderBrush = new SolidColorBrush(c), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3),
                Padding = new Thickness(4, 0, 4, 0), Margin = new Thickness(0, 0, 4, 2), ToolTip = tip,
                Child = new TextBlock { Text = text, FontSize = 11, Foreground = new SolidColorBrush(c) },
            });

        protected static string Text(Argument a) =>
            a?.Expression switch { null => null, System.Activities.Expressions.ITextExpression t => t.ExpressionText, var e => e.GetType().GetProperty("Value")?.GetValue(e)?.ToString() };

        protected internal void RecoverableBadge(Argument recoverable)
        {
            var t = Text(recoverable);
            if (t == null) Badge("Not recoverable", Colors.Firebrick, "Recoverable is empty: Reparo never recovers here.");
            else if (!t.Equals("True", StringComparison.OrdinalIgnoreCase)) Badge(t.Equals("False", StringComparison.OrdinalIgnoreCase) ? "Not recoverable" : "Recoverable when " + t, Colors.DarkOrange, "Recoverable");
        }

        protected WorkflowItemsPresenter Items(string property, string hint)
        {
            var p = new WorkflowItemsPresenter { HintText = hint, MinWidth = 260, MinHeight = 36, Margin = new Thickness(2) };
            p.SetBinding(WorkflowItemsPresenter.ItemsProperty, new Binding("ModelItem." + property) { Source = this });
            var spacer = new FrameworkElementFactory(typeof(Border));
            spacer.SetValue(HeightProperty, 12.0);
            var t = new DataTemplate { VisualTree = spacer };
            t.Seal();
            p.SpacerTemplate = t;
            return p;
        }

        protected WorkflowItemPresenter Item(string property, string hint)
        {
            var p = new WorkflowItemPresenter { HintText = hint, MinWidth = 260, MinHeight = 36, Margin = new Thickness(2) };
            p.SetBinding(WorkflowItemPresenter.ItemProperty, new Binding("ModelItem." + property) { Source = this, Mode = BindingMode.TwoWay });
            return p;
        }

        protected ModelItem Enclosing<T>()
        {
            for (var m = ModelItem?.Parent; m != null; m = m.Parent) if (m.ItemType == typeof(T)) return m;
            return null;
        }
    }

    public sealed class ReparoProcessDesigner : ReparoDesigner
    {
        public ReparoProcessDesigner() : base("P", Icons.Process) =>
            Root.Children.Add(Items("Nodes", "Drop Reparo Activities here. Reparo If, Reparo For Each and Use Application/Browser cards go between them."));

        protected override void AddBadges(Activity a)
        {
            var p = (ReparoProcess)a;
            var caseId = Text(p.CaseId);
            Badge(caseId == null ? "Case id: from the run" : "Case id: " + caseId, Icons.Process, "CaseId");
            Badge($"{p.Variables.Count} Variable{(p.Variables.Count == 1 ? "" : "s")}", Icons.Process, string.Join(", ", p.Variables.Select(v => v.Name + ": " + v.Type.Name)));
            var kept = p.Variables.Where(v => !Rules.Carried(v.Type)).Select(v => v.Name).ToList();
            if (kept.Count > 0) Badge($"{kept.Count} kept live", Colors.DarkOrange, "Not carried to Reparo: " + string.Join(", ", kept));
        }
    }

    public sealed class ReparoActivityDesigner : ReparoDesigner
    {
        public ReparoActivityDesigner() : base("A", Icons.Activity) => Root.Children.Add(Items("Events", "Drop Reparo Events here."));

        protected override void AddBadges(Activity a)
        {
            var x = (ReparoActivity)a;
            RecoverableBadge(x.Recoverable);
            if (Text(x.RecoveryTask) is { } task) Badge("Task: " + task, Icons.Activity, "RecoveryTask (eval only)");
        }
    }

    public sealed class ReparoEventDesigner : ReparoDesigner
    {
        public ReparoEventDesigner() : base("E", Icons.Event) =>
            Root.Children.Add(Item("Body", "Drop the Event's UiPath activities here: one action or read. A Sequence groups several; a Try Catch or Retry Scope may wrap them."));

        protected override void AddBadges(Activity a) => EventBadges(this, (ReparoEventBase)a);

        internal static void EventBadges(ReparoDesigner d, ReparoEventBase e)
        {
            var secure = e.Body != null && new[] { e.Body }.Concat(Rules.Subtree(e.Body)).Any(Rules.TypesSecureText);
            if (e.Secret) d.Badge("Secret", Colors.Firebrick, "Input and states are masked as *** in the UI log.");
            else if (secure) d.Badge("Secret: types secure text", Colors.Firebrick, "An Event that types secure text is secret on its own.");
            d.RecoverableBadge(e.Recoverable);
        }
    }

    public sealed class ReparoSubprocessDesigner : ReparoDesigner
    {
        public ReparoSubprocessDesigner() : base("S", Icons.Subprocess) => Root.Children.Add(Item("Body", "Drop one Invoke Workflow File here."));

        protected override void AddBadges(Activity a)
        {
            var s = (ReparoSubprocess)a;
            ReparoEventDesigner.EventBadges(this, s);
            var invoke = s.Body == null ? null : new[] { s.Body }.Concat(Rules.Kids(s.Body)).FirstOrDefault(k => k.GetType().Name.StartsWith("InvokeWorkflowFile"));
            var path = invoke?.GetType().GetProperty("WorkflowFileName")?.GetValue(invoke) is Argument arg ? Text(arg) : null;
            var literal = path != null && !path.Contains('+') && !path.Contains('(') ? path.Trim('"') : null;
            bool? fromFile = literal != null && literal.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) ? Rules.FileHasReparoProcess(literal) : null;
            // Studio fills Instrumented in from a literal path's file.
            if (fromFile is bool f && f != s.Instrumented)
                Dispatcher.BeginInvoke(new Action(() => ModelItem.Properties["Instrumented"].SetValue(f)));
            var instrumented = fromFile ?? s.Instrumented;
            Badge(instrumented ? "Instrumented: its own run" : "Uninstrumented: this Event's failure", Icons.Subprocess,
                fromFile != null ? $"From {literal}: it {(fromFile.Value ? "has" : "has no")} Reparo Process." : "Declared: the path is an expression, so Studio can't check it.");
            if (fromFile == null && path != null) Badge("declared", Colors.DarkOrange, "Studio can't check an expression path.");
        }
    }

    public sealed class ReparoIfDesigner : ReparoDesigner
    {
        public ReparoIfDesigner() : base("If", Icons.Flow)
        {
            var etb = new ExpressionTextBox { ExpressionType = typeof(bool), HintText = "Condition", MinWidth = 240, Margin = new Thickness(2, 0, 2, 6) };
            etb.SetBinding(ExpressionTextBox.ExpressionProperty, new Binding("ModelItem.Condition") { Source = this, Mode = BindingMode.TwoWay, Converter = new ArgumentToExpressionConverter(), ConverterParameter = "In" });
            etb.SetBinding(ExpressionTextBox.OwnerActivityProperty, new Binding("ModelItem") { Source = this });
            Root.Children.Add(etb);
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            for (var i = 0; i < 2; i++)
            {
                var col = new StackPanel { Margin = new Thickness(2) };
                col.Children.Add(new TextBlock { Text = i == 0 ? "Then" : "Else", FontWeight = FontWeights.SemiBold, Margin = new Thickness(2) });
                var items = Items(i == 0 ? "Then" : "Else", i == 0 ? "Drop Reparo Activities or Events here" : "Drop Reparo Activities or Events here");
                items.MinWidth = 160;
                col.Children.Add(items);
                Grid.SetColumn(col, i);
                grid.Children.Add(col);
            }
            Root.Children.Add(grid);
        }

        protected override void AddBadges(Activity a) { }
    }

    public sealed class ReparoForEachDesigner : ReparoDesigner
    {
        public ReparoForEachDesigner() : base("∀", Icons.Flow)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 2, 6) };
            row.Children.Add(new TextBlock { Text = "For each ", VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(VariablePicker("Item", "item"));
            row.Children.Add(new TextBlock { Text = " in ", VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(VariablePicker("Over", "list"));
            Root.Children.Add(row);
            Root.Children.Add(Items("Nodes", "Drop Reparo Activities or Events here: the body runs once per item."));
        }

        ComboBox VariablePicker(string property, string hint)
        {
            var cb = new ComboBox { MinWidth = 110, IsEditable = true, ToolTip = $"A Variable of the Reparo Process ({hint})" };
            cb.SetBinding(ComboBox.TextProperty, new Binding("ModelItem." + property) { Source = this, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus });
            cb.DropDownOpened += (_, _) =>
            {
                var vars = Enclosing<ReparoProcess>()?.Properties["Variables"].Collection;
                cb.ItemsSource = vars?.Select(v => (string)v.Properties["Name"].ComputedValue).ToList();
            };
            return cb;
        }

        protected override void AddBadges(Activity a) { }
    }


    public sealed class ReparoWhileDesigner : ReparoDesigner
    {
        public ReparoWhileDesigner() : base("W", Icons.Flow)
        {
            var etb = new ExpressionTextBox { ExpressionType = typeof(bool), HintText = "Condition", MinWidth = 240, Margin = new Thickness(2, 0, 2, 6) };
            etb.SetBinding(ExpressionTextBox.ExpressionProperty, new Binding("ModelItem.Condition") { Source = this, Mode = BindingMode.TwoWay });
            etb.SetBinding(ExpressionTextBox.OwnerActivityProperty, new Binding("ModelItem") { Source = this });
            Root.Children.Add(etb);
            Root.Children.Add(Items("Nodes", "Drop Reparo Activities or Events here: the body runs while the condition holds."));
        }

        protected override void AddBadges(Activity a) =>
            Badge(((ReparoWhile)a).CheckFirst ? "While: checks before each pass" : "Do While: checks after each pass", Icons.Flow, "Check first");
    }

    public sealed class ReparoSwitchDesigner : ReparoDesigner
    {
        public ReparoSwitchDesigner() : base("Sw", Icons.Flow)
        {
            var etb = new ExpressionTextBox { HintText = "Expression", MinWidth = 240, Margin = new Thickness(2, 0, 2, 6) };
            etb.SetBinding(ExpressionTextBox.ExpressionProperty, new Binding("ModelItem.Expression") { Source = this, Mode = BindingMode.TwoWay, Converter = new ArgumentToExpressionConverter(), ConverterParameter = "In" });
            etb.SetBinding(ExpressionTextBox.OwnerActivityProperty, new Binding("ModelItem") { Source = this });
            Root.Children.Add(etb);
            // One column per case, then Default. Each case's drop zone binds to that case's Nodes.
            var cases = new ItemsControl();
            cases.SetBinding(ItemsControl.ItemsSourceProperty, new Binding("ModelItem.Cases") { Source = this });
            var panel = new FrameworkElementFactory(typeof(StackPanel));
            panel.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            cases.ItemsPanel = new ItemsPanelTemplate(panel);
            var col = new FrameworkElementFactory(typeof(StackPanel));
            col.SetValue(MarginProperty, new Thickness(2));
            var head = new FrameworkElementFactory(typeof(TextBlock));
            head.SetBinding(TextBlock.TextProperty, new Binding("Value") { StringFormat = "Case {0}" });
            head.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            col.AppendChild(head);
            var drop = new FrameworkElementFactory(typeof(WorkflowItemsPresenter));
            drop.SetBinding(WorkflowItemsPresenter.ItemsProperty, new Binding("Nodes"));
            drop.SetValue(WorkflowItemsPresenter.HintTextProperty, "Drop Reparo Activities or Events here");
            drop.SetValue(MinWidthProperty, 150.0);
            drop.SetValue(MinHeightProperty, 36.0);
            col.AppendChild(drop);
            var t = new DataTemplate { VisualTree = col };
            t.Seal();
            cases.ItemTemplate = t;
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(cases);
            var def = new StackPanel { Margin = new Thickness(2) };
            def.Children.Add(new TextBlock { Text = "Default", FontWeight = FontWeights.SemiBold });
            var items = Items("Default", "Drop Reparo Activities or Events here");
            items.MinWidth = 150;
            def.Children.Add(items);
            row.Children.Add(def);
            Root.Children.Add(row);
        }

        protected override void AddBadges(Activity a) => Badge($"{((ReparoSwitchBase)a).Arms.Count() - 1} cases", Icons.Flow);
    }

    /// <summary>Studio calls this for every assembly of an activity package.</summary>
    public sealed class DesignerMetadata : IRegisterMetadata
    {
        public void Register()
        {
            var b = new AttributeTableBuilder();
            void Add(Type t, Type designer, string help) =>
                b.AddCustomAttributes(t, new DesignerAttribute(designer), new CategoryAttribute("Reparo"), new DescriptionAttribute(help));
            Add(typeof(ReparoProcess), typeof(ReparoProcessDesigner), "Holds a Process and its Variables.");
            Add(typeof(ReparoActivity), typeof(ReparoActivityDesigner), "Groups the Events of one Activity.");
            Add(typeof(ReparoEvent), typeof(ReparoEventDesigner), "One Event: one action or read Reparo can recover.");
            Add(typeof(ReparoSubprocess), typeof(ReparoSubprocessDesigner), "The Event that invokes a workflow file.");
            Add(typeof(ReparoIf), typeof(ReparoIfDesigner), "An exclusive gateway between Events.");
            Add(typeof(ReparoForEach), typeof(ReparoForEachDesigner), "A loop over a list Variable.");
            Add(typeof(ReparoWhile), typeof(ReparoWhileDesigner), "A loop while a condition holds: While or Do While.");
            Add(typeof(ReparoSwitch<>), typeof(ReparoSwitchDesigner), "An exclusive gateway with one arm per value.");
            MetadataStore.AddAttributeTable(b.CreateTable());
        }
    }
}
