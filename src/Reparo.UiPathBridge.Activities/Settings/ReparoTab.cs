using System.Globalization;
using Reparo.UiPathBridge.Core;
using UiPath.Studio.Activities.Api;
using UiPath.Studio.Activities.Api.Settings;

namespace Reparo.UiPathBridge.Activities;

/// <summary>The Reparo tab in Project Settings, one field per row of the settings table.</summary>
public sealed class ReparoTab : IRegisterWorkflowDesignApi
{
    public void Initialize(IWorkflowDesignApi api)
    {
        if (!api.HasFeature(DesignFeatureKeys.Settings))
        {
            return;
        }

        var tab = new SettingsCategory
        {
            Key = "Reparo",
            Header = "Reparo",
            Description = "Where this project's runs reach Reparo. A REPARO_* environment variable on the Robot's machine overrides each value.",
        };
        api.Settings.AddCategory(tab);
        foreach (var section in SettingsTable.Tab.GroupBy(setting => setting.Section))
        {
            var (title, description) = Heading(section.Key);
            var shown = new SettingsSection { Key = $"Reparo.{section.Key}", Title = title, Description = description, IsExpanded = true };
            api.Settings.AddSection(tab, shown);
            foreach (var setting in section)
            {
                api.Settings.AddSetting(shown, Field(setting));
            }
        }
    }

    private static (string Title, string Description) Heading(SettingSection section) => section switch
    {
        SettingSection.Connection => ("Connection", "Reparo's server, and how long a run waits for it."),
        SettingSection.RobotKey => (
            "Robot key",
            "The key itself never goes here: the published package carries Project Settings in plain text. Name a Credential asset, or set REPARO_ROBOT_KEY on the Robot's machine."),
        SettingSection.Recovery => ("Recovery", "What the Bridge sends Reparo, and how Reparo acts on the screen."),
    };

    private static SettingDescriptionBase Field(Setting setting) => setting.Editor switch
    {
        SettingEditor.Text => new SingleValueEditorDescription<string>
        {
            Key = setting.TabKey,
            Label = setting.Label,
            Description = setting.Description,
            DefaultValue = setting.Fallback,
            Validate = typed => setting.Problem(typed ?? string.Empty),
        },
        SettingEditor.Number => new SingleValueEditorDescription<int>
        {
            Key = setting.TabKey,
            Label = setting.Label,
            Description = setting.Description,
            DefaultValue = int.Parse(setting.Fallback, CultureInfo.InvariantCulture),
            Validate = typed => setting.Problem(typed.ToString(CultureInfo.InvariantCulture)),
        },
        SettingEditor.Choice => new SingleValueSelectorDescription
        {
            Key = setting.TabKey,
            Label = setting.Label,
            Description = setting.Description,
            Values = setting.Choices.ToArray(),
            DefaultValue = setting.Fallback,
            GetDisplayValue = choice => choice,
        },
    };
}
