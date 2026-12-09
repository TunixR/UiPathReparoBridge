using System.Text.Json;

namespace Reparo.UiPathBridge.Core;

internal static class Payload
{
    public static string Of(BlockDefinition process, BlockDefinition activity, BlockDefinition failedEvent, string caseId, IReadOnlyList<string> modalities) =>
        JsonSerializer.Serialize(new
        {
            contract_version = 2,
            task_name = process.Name,
            platform = "uipath",
            os = "Windows",
            variables = new { },
            ui_log = Array.Empty<object>(),
            errored_act = new
            {
                case_id = caseId,
                activity_id = activity.Id,
                activity_name = activity.Name,
                event_id = "1",
                event_name = failedEvent.Name,
                model_event_id = failedEvent.Id,
                action_type = "none",
                application = (string?)null,
                input = (string?)null,
                error_code = "UiActionFailed",
                error_description = "A UI action in this Event failed.",
            },
            model = BpmnModel.Of(process),
            capabilities = new { modalities, ocr = false },
            recovery_task = activity.Name,
        });
}
