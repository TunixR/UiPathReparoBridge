using System.Activities;
using System.Collections.Concurrent;
using System.Data;

// UiPath's Classic UI activities, with the members the Bridge reads by name, as the reflection dump of
// UiPath.UIAutomation.Activities 25.10 shows them.
namespace UiPath.Core
{
    internal sealed class Selector
    {
        public Selector(string theSelector) => Text = theSelector;

        internal string Text { get; }
    }

    // Show and Shows are the stand-ins' own.
    internal sealed class UiElement
    {
        private static readonly ConcurrentDictionary<string, UiElement> Screen = new();
        private readonly ConcurrentDictionary<string, object> attributes;

        public UiElement(Selector selector, int timeout)
            : this(Screen.TryGetValue(selector.Text, out var shown) ? shown.attributes : throw new InvalidOperationException("not on the screen"))
        {
        }

        private UiElement(ConcurrentDictionary<string, object> attributes) => this.attributes = attributes;

        public static UiElement Show(string selector, params (string Name, object Value)[] attributes)
        {
            var shown = new UiElement(new ConcurrentDictionary<string, object>());
            foreach (var (name, value) in attributes)
            {
                shown.Shows(name, value);
            }

            return Screen[selector] = shown;
        }

        internal static UiElement? At(string selector) => Screen.GetValueOrDefault(selector);

        public void Shows(string attribute, object value) => attributes[attribute] = value;

        public object Get(string attribute, bool refresh = false) =>
            attributes.TryGetValue(attribute, out var value) ? value : throw new InvalidOperationException("no such attribute");
    }

    internal enum ClickType
    {
        CLICK_SINGLE,
        CLICK_DOUBLE,
    }
}

namespace UiPath.Core.Activities
{
    internal sealed class Target
    {
        public InArgument<string>? Selector { get; set; }
    }

    internal sealed class Click : CodeActivity
    {
        public Target? Target { get; set; }

        public InArgument<ClickType>? ClickType { get; set; }

        public InArgument<bool>? ContinueOnError { get; set; }

        protected override void CacheMetadata(CodeActivityMetadata metadata)
        {
            base.CacheMetadata(metadata);
            if (Target?.Selector is { } selector)
            {
                var argument = new RuntimeArgument("Selector", typeof(string), ArgumentDirection.In);
                metadata.Bind(selector, argument);
                metadata.AddArgument(argument);
            }
        }

        protected override void Execute(CodeActivityContext context)
        {
        }
    }

    // UiPath builds some Classic activities from other activities: its own children are no business of the author's.
    internal sealed class SetValue : Activity
    {
        public SetValue() => Implementation = () => new Click { Target = Target };

        public Target? Target { get; set; }

        public InArgument<string>? Text { get; set; }
    }

    internal sealed class ExtractData : CodeActivity
    {
        public Target? Target { get; set; }

        public InOutArgument<DataTable>? DataTable { get; set; }

        protected override void Execute(CodeActivityContext context)
        {
            var table = new DataTable();
            table.Columns.Add("Request");
            table.Columns.Add("Amount", typeof(decimal));
            table.Rows.Add("104", 12.5m);
            table.Rows.Add("105", 7m);
            DataTable?.Set(context, table);
        }
    }
}
