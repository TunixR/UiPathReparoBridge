using System.Activities;
using System.Data;

// UiPath's Classic UI activities, with the members the Bridge reads by name, as the reflection dump of
// UiPath.UIAutomation.Activities 25.10 shows them.
namespace UiPath.Core
{
    internal sealed class UiElement
    {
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
