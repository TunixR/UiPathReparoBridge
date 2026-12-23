using System.Activities;
using System.Security;
using UiPath.Core;

// UiPath's Modern UI activities, with the members the Bridge reads by name, as the reflection dump of
// UiPath.UIAutomation.Activities 25.10 shows them. Fails, Does and Reads are the stand-ins' own.
namespace UiPath.UIAutomationNext
{
    internal class Target
    {
        public string? FriendlyName { get; set; }

        public string? Text { get; set; }

        // The element's selector below its window, whatever the name says.
        public InArgument<string>? FullSelectorArgument { get; set; }
    }

    internal sealed class TargetAnchorable : Target
    {
        public InArgument<string>? ScopeSelectorArgument { get; set; }
    }

    internal enum NClickType
    {
        Single,
        Double,
    }
}

namespace UiPath.UIAutomationNext.Activities
{
    internal abstract class TargetBase : NativeActivity
    {
        public TargetAnchorable? Target { get; set; }

        // UiPath sets it whether or not the author uses it.
        public OutArgument<UiElement>? OutUiElement { get; set; } = new();

        public InArgument<bool>? ContinueOnError { get; set; }

        internal Exception? Fails { get; set; }

        internal Action? Does { get; set; }

        protected override void CacheMetadata(NativeActivityMetadata metadata)
        {
            base.CacheMetadata(metadata);
            Bind(Target?.ScopeSelectorArgument, "ScopeSelectorArgument");
            Bind(Target?.FullSelectorArgument, "FullSelectorArgument");

            void Bind(InArgument<string>? selector, string name)
            {
                if (selector is not null)
                {
                    var argument = new RuntimeArgument(name, typeof(string), ArgumentDirection.In);
                    metadata.Bind(selector, argument);
                    metadata.AddArgument(argument);
                }
            }
        }

        protected override void Execute(NativeActivityContext context)
        {
            if (Fails is not null)
            {
                if (ContinueOnError?.Get(context) == true)
                {
                    return;
                }

                throw Fails;
            }

            Does?.Invoke();
            Perform(context);
            OutUiElement?.Set(context, UiElement.At(Target?.ScopeSelectorArgument?.Get(context) + Target?.FullSelectorArgument?.Get(context))!);
        }

        protected virtual void Perform(NativeActivityContext context)
        {
        }
    }

    internal sealed class NClick : TargetBase
    {
        public NClickType ClickType { get; set; }
    }

    internal sealed class NTypeInto : TargetBase
    {
        public InArgument<string>? Text { get; set; }

        public InArgument<SecureString>? SecureText { get; set; }

        public bool IsPassword { get; set; }
    }

    internal sealed class NGetText : TargetBase
    {
        public OutArgument<string>? TextString { get; set; }

        internal string Reads { get; set; } = "";

        protected override void Perform(NativeActivityContext context) => TextString?.Set(context, Reads);
    }

    internal sealed class NCheckState : TargetBase
    {
        public OutArgument<bool>? Result { get; set; }

        public Activity? IfExists { get; set; }

        public Activity? IfNotExists { get; set; }
    }
}
