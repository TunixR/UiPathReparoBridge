using System.Text.Json;

namespace Reparo.UiPathBridge.Core;

internal static class Payload
{
    public static string Of(BlockDefinition process, BlockDefinition activity, BlockDefinition failedEvent, UiError error, string caseId, IReadOnlyList<string> modalities) =>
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
                error_code = TextOf(error.Code),
                error_description = error.Description,
            },
            model = BpmnModel.Of(process),
            capabilities = new { modalities, ocr = false },
            recovery_task = activity.Name,
        });

    private static string TextOf(ErrorCode code) => code switch
    {
        ErrorCode.UiElementTimeout => "UiElementTimeout",
        ErrorCode.UiElementAmbiguous => "UiElementAmbiguous",
        ErrorCode.UiActionFailed => "UiActionFailed",
        ErrorCode.ExpectationNotMet => "ExpectationNotMet",
    };
}
