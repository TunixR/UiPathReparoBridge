using System.Data;
using System.Text.Json;

namespace Reparo.UiPathBridge.Core;

internal sealed record CarriedVariable(Type Type, JsonElement Json, DataTable? EmptyTable);
