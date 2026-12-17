using System.Globalization;
using System.Text.Json;

namespace Reparo.UiPathBridge.Core;

internal static class Payload
{
    private const string NoUiActivity = "none";

    public static string Of(BlockDefinition process, string model, IReadOnlyDictionary<string, JsonElement> variables, IReadOnlyList<LoggedEvent> uiLog, ErroredActivity errored, string caseId, IReadOnlyList<string> modalities) =>
        JsonSerializer.Serialize(new
        {
            contract_version = 2,
            task_name = process.Name,
            platform = "uipath",
            os = "Windows",
            variables,
            ui_log = uiLog.Select((logged, index) => new
            {
                case_id = caseId,
                activity_id = logged.Activity.Id,
                activity_name = logged.Activity.Name,
                event_id = Number(index + 1),
                event_name = logged.EventName,
                model_event_id = logged.Event.Id,
                action_type = logged.Did?.ActionType ?? NoUiActivity,
                application = logged.Did?.Application,
                input = logged.Did?.Input?.Text,
                ui_element_target = logged.Did?.Target,
                ui_group = logged.Did?.Group,
                timestamp = (logged.Did?.At ?? logged.ClosedAt).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
                previous_state = logged.Did?.PreviousState.Text,
                current_state = logged.Did?.CurrentState.Text,
            }),
            errored_act = new
            {
                case_id = caseId,
                activity_id = errored.Activity.Id,
                activity_name = errored.Activity.Name,
                event_id = Number(uiLog.Count + 1),
                event_name = errored.EventName,
                model_event_id = errored.Event.Id,
                action_type = errored.Attempt?.ActionType ?? NoUiActivity,
                application = errored.Application,
                input = errored.Attempt?.Input?.Text,
                error_code = errored.Error.Code.ToString(),
                error_description = errored.Error.Description,
            },
            model,
            capabilities = new { modalities, ocr = false },
            recovery_task = errored.Activity.Name,
        });

    private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);
}
