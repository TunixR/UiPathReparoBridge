using System.Globalization;
using System.Text.Json;

namespace Reparo.UiPathBridge.Core;

internal static class Payload
{
    private const string NoUiActivity = "none";

    public static string Of(BlockDefinition process, string model, IReadOnlyDictionary<string, JsonElement> variables, IReadOnlyList<TaskEvent> uiLog, ErroredActivity errored, string caseId, IReadOnlyList<RecoveryActionDefinition> recoveryActions) =>
        JsonSerializer.Serialize(new
        {
            contract_version = 4,
            process_name = process.Name,
            platform = "uipath",
            os = "Windows",
            variables,
            ui_log = uiLog.Select((taskEvent, index) => new
            {
                case_id = caseId,
                activity_id = taskEvent.Activity.Id,
                activity_name = taskEvent.Activity.Name,
                event_id = Number(index + 1),
                event_name = taskEvent.Name,
                task_id = taskEvent.Task.Id,
                action_type = taskEvent.Logged?.ActionType ?? NoUiActivity,
                application = taskEvent.Logged?.Application,
                input = taskEvent.Logged?.Input?.Text,
                ui_element_target = taskEvent.Logged?.Target,
                ui_group = taskEvent.Logged?.Group,
                timestamp = (taskEvent.Logged?.At ?? taskEvent.ClosedAt).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
                previous_state = taskEvent.Logged?.PreviousState.Text,
                current_state = taskEvent.Logged?.CurrentState.Text,
            }),
            errored_act = new
            {
                case_id = caseId,
                activity_id = errored.Event.Activity.Id,
                activity_name = errored.Event.Activity.Name,
                event_id = Number(uiLog.Count + 1),
                event_name = errored.Event.Name,
                task_id = errored.Event.Task.Id,
                action_type = errored.Event.Attempt?.ActionType ?? NoUiActivity,
                application = errored.Application,
                input = errored.Event.Attempt?.Input?.Text,
                error_code = errored.Error.Code.ToString(),
                error_description = errored.Error.Description,
            },
            model,
            recovery_task = errored.RecoveryTask,
            recovery_actions = recoveryActions.Select(action => new { name = action.Name, description = action.Description, input_schema = action.InputSchema }),
        });

    private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);
}
