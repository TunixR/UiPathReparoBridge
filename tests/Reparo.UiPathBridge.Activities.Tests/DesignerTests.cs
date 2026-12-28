using System.Activities;
using System.Activities.Expressions;
using System.Activities.Presentation;
using System.Activities.Presentation.Model;
using System.Activities.Presentation.View;
using System.Activities.Statements;
using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Xaml;
using UiPath.UIAutomationNext.Activities;

namespace Reparo.UiPathBridge.Activities.Tests;

[Collection(InStudio.Name)]
public class DesignerTests
{
    public static IEnumerable<object[]> ZonesOfEachBlock => new[]
    {
        new object[] { new ReparoProcess(), new[] { "Body" } },
        new object[] { new ReparoActivity(), new[] { "Body" } },
        new object[] { new ReparoTask(), new[] { "Body" } },
        new object[] { new ReparoSubprocess(), new[] { "Body" } },
        new object[] { new ReparoIf(), new[] { "Then", "Else" } },
        new object[] { new ReparoForEach(), new[] { "Body" } },
        new object[] { new ReparoWhile(), new[] { "Body" } },
        new object[] { new ReparoSwitch<int> { Cases = { [7] = null! } }, new[] { "Case 7", "Default" } },
        new object[] { new ReparoBreak(), Array.Empty<string>() },
        new object[] { new ReparoContinue(), Array.Empty<string>() },
    };

    [Theory]
    [MemberData(nameof(ZonesOfEachBlock))]
    public void ABlockTakesWhatIsDroppedOnEachOfItsArms(ReparoBlock block, string[] arms) =>
        OpenWorkflow.Open(new Sequence { Activities = { block } }, studio =>
        {
            Assert.Equal(arms.Length, Hints(studio, block));

            foreach (var zone in ZonesOf(studio, block))
            {
                studio.Drop(typeof(WriteLine), zone);
            }

            Assert.Equal(arms.Select(_ => typeof(WriteLine)), ZonesOf(studio, block).SelectMany(Held).Select(dropped => dropped.ItemType));
            Assert.Equal(0, Hints(studio, block));
            if (arms.Length > 1)
            {
                Assert.Equal(arms, studio.Shown<TextBlock>(block).Select(text => text.Text).Where(arms.Contains));
            }
        });

    [Fact]
    public void ABlockDroppedAboveAnotherGoesFirst()
    {
        var there = new ReparoTask();
        var loop = new ReparoWhile { Body = { there } };
        OpenWorkflow.Open(loop, studio =>
        {
            studio.Drop(typeof(ReparoBreak), ZonesOf(studio, loop).Single(), height: 3);

            Assert.Collection(loop.Body, first => Assert.IsType<ReparoBreak>(first), second => Assert.Same(there, second));
        });
    }

    public static IEnumerable<object[]> BadgesOfEachBlock => new[]
    {
        new object[] { new ReparoProcess(), new[] { "Case id: from the run", "0 Variables" } },
        new object[]
        {
            new ReparoProcess { CaseId = new Written<string>("invoice.Number"), Variables = { new Variable<int>("total"), new Variable<SecureString>("pin") } },
            new[] { "Case id: invoice.Number", "2 Variables", "1 kept live" },
        },
        new object[] { new ReparoProcess { CaseId = new Literal<string>(" ") }, new[] { "Case id: from the run", "0 Variables" } },
        new object[] { new ReparoActivity(), Array.Empty<string>() },
        new object[]
        {
            new ReparoActivity { Recoverable = new InArgument<bool>(new Written<bool>("total < 100")), RecoveryTask = "Approve the request" },
            new[] { "Recoverable when total < 100", "Recovery task: Approve the request" },
        },
        new object[] { new ReparoActivity { Recoverable = false, RecoveryTask = " " }, new[] { "Not recoverable" } },
        new object[] { new ReparoTask { Recoverable = new InArgument<bool>(new Written<bool>("False")) }, new[] { "Not recoverable" } },
        new object[] { new ReparoTask { Recoverable = new InArgument<bool>(new Written<bool>("True")) }, Array.Empty<string>() },
        new object[] { new ReparoTask { Recoverable = new() }, new[] { "Not recoverable" } },
        new object[] { new ReparoTask { Secret = true }, new[] { "Secret" } },
        new object[] { new ReparoTask { Body = TypesThePin() }, new[] { "Secret: types secure text" } },
        new object[] { new ReparoSubprocess { Recoverable = false }, new[] { "Uninstrumented: this Task's failure", "Not recoverable" } },
        new object[] { new ReparoSubprocess { Instrumented = true }, new[] { "Instrumented: its own run" } },
        new object[] { new ReparoWhile(), new[] { "Checks before each pass" } },
        new object[] { new ReparoWhile { CheckFirst = false }, new[] { "Checks after each pass" } },
        new object[] { new ReparoBreak(), Array.Empty<string>() },
    };

    [Theory]
    [MemberData(nameof(BadgesOfEachBlock))]
    public void ABlockShowsItsSettingsAsBadges(ReparoBlock block, string[] badges) =>
        OpenWorkflow.Open(new Sequence { Activities = { block } }, studio => Assert.Equal(badges, studio.Badges(block)));

    public static IEnumerable<object[]> EachIconAndBadgeColor =>
        ZonesOfEachBlock.Select(row => new[] { row[0] }).Append(new object[] { new ReparoTask { Recoverable = false } });

    [Theory]
    [MemberData(nameof(EachIconAndBadgeColor))]
    public void ABlocksIconAndBadgesShowInStudiosLightAndDarkThemes(ReparoBlock block) =>
        OpenWorkflow.Open(new Sequence { Activities = { block } }, studio =>
        {
            var badges = studio.Shown<Badge>(block).ToList();
            var colors = badges.Select(badge => ((SolidColorBrush)badge.BorderBrush).Color).Prepend(studio.IconColor(block));
            Assert.All(colors, color => Assert.InRange(StudioTheme.LowestContrast(color), StudioTheme.ReadableContrast, double.MaxValue));
            Assert.All(badges, badge => Assert.Equal(TextElement.GetForeground(badge), ((TextBlock)badge.Child).Foreground));
        });

    [Fact]
    public void AJumpNamesTheInnermostLoopAroundIt()
    {
        var (leaves, nextPass, afterTheInnerLoop) = (new ReparoBreak(), new ReparoContinue(), new ReparoContinue());
        var inner = new ReparoWhile { DisplayName = "Each line", Body = { new ReparoIf { Then = { leaves }, Else = { nextPass } } } };
        var outer = new ReparoForEach { DisplayName = "Each request", Body = { inner, afterTheInnerLoop } };

        OpenWorkflow.Open(outer, studio =>
        {
            Assert.Equal(new[] { "Leaves Each line" }, studio.Badges(leaves));
            Assert.Equal(new[] { "Next pass of Each line" }, studio.Badges(nextPass));
            Assert.Equal(new[] { "Next pass of Each request" }, studio.Badges(afterTheInnerLoop));

            studio.Change(() => studio.Item(inner).Properties["DisplayName"].SetValue("Each cost line"));

            Assert.Equal(new[] { "Leaves Each cost line" }, studio.Badges(leaves));
        });
    }

    [Fact]
    public void ATaskTurnsSecretAsSecureTypingIsDroppedInsideItsBody()
    {
        var steps = new Sequence();
        var task = new ReparoTask { Body = steps };

        OpenWorkflow.Open(task, studio =>
        {
            studio.Change(() => studio.Item(steps).Properties["Activities"].Collection.Add(TypesThePin()));

            Assert.Equal(new[] { "Secret: types secure text" }, studio.Badges(task));

            studio.Undo();

            Assert.Empty(studio.Badges(task));
        });
    }

    public static IEnumerable<object[]> ExpressionsOfEachBlock => new[]
    {
        new object[] { new ReparoIf(), new[] { "Condition" }, new Activity[] { new Written<bool>("total > budget") } },
        new object[] { new ReparoForEach(), new[] { "Item", "Over" }, new Activity[] { new Written<object>("request"), new Written<IList>("requests") } },
        new object[] { new ReparoWhile(), new[] { "Condition" }, new Activity[] { new Written<bool>("queue.Any()") } },
        new object[] { new ReparoSwitch<int>(), new[] { "Expression" }, new Activity[] { new Written<int>("level") } },
    };

    [Theory]
    [MemberData(nameof(ExpressionsOfEachBlock))]
    public void AnExpressionWrittenOnTheCanvasIsTheBlocks(ReparoBlock block, string[] properties, Activity[] written) =>
        OpenWorkflow.Open(new Sequence { Activities = { block } }, studio =>
        {
            var boxes = studio.Shown<ExpressionTextBox>(block).ToList();
            Assert.Equal(written.Select(expression => ((ActivityWithResult)expression).ResultType), boxes.Select(box => box.ExpressionType));

            foreach (var (box, expression) in boxes.Zip(written))
            {
                studio.Change(() => box.Expression = studio.New(expression));
            }

            Assert.Equal(written, properties.Select(property => studio.Item(block).Properties[property].ComputedValue).Select(value => value is Argument argument ? argument.Expression : value));
            studio.Undo();
            Assert.Null(boxes[^1].Expression);
        });

    [Fact]
    public void ASwitchTakesACaseAndWhatIsDroppedInIt()
    {
        var level = new ReparoSwitch<int>();
        OpenWorkflow.Open(new Sequence { Activities = { level } }, studio =>
        {
            AddCase(studio, level, "7");
            var (escalate, approve) = (new ReparoTask(), new ReparoTask());
            var zones = studio.Shown<WorkflowItemPresenter>(level).ToList();
            studio.Change(() => zones[0].Item = studio.New(escalate));
            studio.Change(() => zones[1].Item = studio.New(approve));

            Assert.Equal(new[] { "Case 7", "Default" }, ArmLabels(studio, level));
            Assert.Equal((escalate, approve), (level.Cases[7], level.Default));

            studio.Click(level, "Remove");

            Assert.Empty(level.Cases);
            Assert.Single(studio.Shown<WorkflowItemPresenter>(level));
        });
    }

    [Fact]
    public void ASwitchShowsEachCaseUnderItsOwnValueAfterOneIsRemoved()
    {
        var level = new ReparoSwitch<int> { Cases = { [1] = new ReparoTask { DisplayName = "One" }, [2] = new ReparoTask { DisplayName = "Two" } } };
        OpenWorkflow.Open(new Sequence { Activities = { level } }, studio =>
        {
            studio.Click(level, "Remove");

            Assert.Equal(new[] { ("Case 2", "Two") }, Cases());

            studio.Undo();

            Assert.Equal(new[] { ("Case 1", "One"), ("Case 2", "Two") }, Cases().OrderBy(@case => @case.Label));

            IEnumerable<(string Label, string Body)> Cases() => ArmLabels(studio, level).SkipLast(1)
                .Zip(studio.Shown<WorkflowItemPresenter>(level), (label, zone) => (label, ((Activity)zone.Item.GetCurrentValue()).DisplayName));
        });
    }

    [Fact]
    public void ASwitchReadsACaseTheSameInEveryCulture()
    {
        var level = new ReparoSwitch<double>();
        OpenWorkflow.Open(new Sequence { Activities = { level } }, studio =>
        {
            var before = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo("es-ES");
            try
            {
                AddCase(studio, level, "1.5");
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }

            Assert.Equal(new[] { 1.5 }, level.Cases.Keys);
        });
    }

    [Theory]
    [InlineData("high")]
    [InlineData("")]
    [InlineData("7")]
    public void ASwitchRefusesACaseThatIsNoValueOfItsTypeOrIsThere(string typed)
    {
        var level = new ReparoSwitch<int> { Cases = { [7] = new ReparoTask() } };
        OpenWorkflow.Open(new Sequence { Activities = { level } }, studio =>
        {
            AddCase(studio, level, typed);

            Assert.Equal(new[] { 7 }, level.Cases.Keys);
            Assert.Equal(typed, NewCase(studio, level).Text);
        });
    }

    [Fact]
    public void TheActivitiesPanelListsEveryBlockUnderReparo()
    {
        var listed = typeof(ReparoBlock).Assembly.GetExportedTypes()
            .Where(type => !type.IsAbstract && (typeof(Activity).IsAssignableFrom(type) || type.GetInterfaces().Any(implemented => implemented.Name.StartsWith("IActivityTemplateFactory", StringComparison.Ordinal))))
            .Select(TypeDescriptor.GetAttributes)
            .Where(attributes => attributes.OfType<BrowsableAttribute>().All(attribute => attribute.Browsable))
            .ToList();

        Assert.Equal(
            new[]
            {
                "Reparo Activity", "Reparo Break", "Reparo Continue", "Reparo For Each", "Reparo If", "Reparo Process", "Reparo Subprocess", "Reparo Switch",
                "Reparo Task", "Reparo While",
            },
            listed.Select(attributes => attributes.OfType<DisplayNameAttribute>().Single().DisplayName).OrderBy(name => name));
        Assert.All(listed, attributes => Assert.Equal("Reparo", attributes.OfType<CategoryAttribute>().Single().Category));
        Assert.All(listed, attributes => Assert.NotEmpty(attributes.OfType<DescriptionAttribute>().Single().Description));
    }

    [Fact]
    public void ADroppedReparoProcessStartsWithAnActivityAndATask()
    {
        var scope = new ReparoWhile();
        OpenWorkflow.Open(scope, studio =>
        {
            studio.Drop(typeof(ReparoProcessFactory), ZonesOf(studio, scope).Single());

            var process = Assert.IsType<ReparoProcess>(Assert.Single(scope.Body));
            var activity = Assert.IsType<ReparoActivity>(Assert.Single(process.Body));
            Assert.Null(Assert.IsType<ReparoTask>(Assert.Single(activity.Body)).Body);
            Assert.Equal(("Reparo Process", "Reparo Activity", "Reparo Task"), (process.DisplayName, activity.DisplayName, activity.Body[0].DisplayName));
        });
    }

    [Fact]
    public void AFileWithChildrenWrittenDirectlyInsideTheBlocksOpensAndSaves()
    {
        const string Xaml = @"<ReparoProcess xmlns='clr-namespace:Reparo.UiPathBridge.Activities;assembly=Reparo.UiPathBridge.Activities'
                           xmlns:a='http://schemas.microsoft.com/netfx/2009/xaml/activities'>
              <ReparoActivity>
                <ReparoForEach><ReparoTask><a:WriteLine /></ReparoTask></ReparoForEach>
                <ReparoWhile><ReparoSubprocess><a:WriteLine /></ReparoSubprocess></ReparoWhile>
              </ReparoActivity>
            </ReparoProcess>";

        OpenWorkflow.Open((ReparoProcess)XamlServices.Parse(Xaml), studio =>
        {
            var saved = (ReparoProcess)XamlServices.Parse(studio.Xaml);

            var loops = Assert.IsType<ReparoActivity>(saved.Body[0]).Body;
            Assert.IsType<WriteLine>(Assert.IsType<ReparoTask>(Assert.IsType<ReparoForEach>(loops[0]).Body[0]).Body);
            Assert.IsType<WriteLine>(Assert.IsType<ReparoSubprocess>(Assert.IsType<ReparoWhile>(loops[1]).Body[0]).Body);
        });
    }

    private static void AddCase(OpenWorkflow studio, Activity block, string typed)
    {
        NewCase(studio, block).Text = typed;
        studio.Click(block, "Add case");
    }

    // A block's title is a text box too, and comes first.
    private static TextBox NewCase(OpenWorkflow studio, Activity block) => studio.Shown<TextBox>(block).Last();

    private static Switch<string> TypesThePin() => new() { Cases = { ["PIN"] = new NTypeInto { SecureText = new(new Written<SecureString>("pin")) } } };

    private static List<FrameworkElement> ZonesOf(OpenWorkflow studio, ReparoBlock block) =>
        studio.Shown<WorkflowItemsPresenter>(block).Concat<FrameworkElement>(studio.Shown<WorkflowItemPresenter>(block)).ToList();

    private static IEnumerable<string> ArmLabels(OpenWorkflow studio, ReparoBlock block) =>
        studio.Shown<TextBlock>(block).Select(text => text.Text).Where(text => text is "Default" || text.StartsWith("Case", StringComparison.Ordinal));

    private static int Hints(OpenWorkflow studio, ReparoBlock block) =>
        studio.Shown<TextBlock>(block).Count(text => text.IsVisible && text.Text.StartsWith("Drop", StringComparison.Ordinal));

    private static IEnumerable<ModelItem> Held(FrameworkElement zone) =>
        zone is WorkflowItemsPresenter several ? several.Items : new[] { ((WorkflowItemPresenter)zone).Item }.OfType<ModelItem>();
}
