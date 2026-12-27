using System.Text.Json;
using System.Text.Json.Serialization;
using ClassIsland.Suite.Protocol.Rpc;

namespace ClassIsland.Suite.Protocol.Models;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    PropertyNameCaseInsensitive = true,
    WriteIndented = false)]
[JsonSerializable(typeof(JsonRpcEnvelope))]
[JsonSerializable(typeof(JsonRpcError))]
[JsonSerializable(typeof(SuiteRectPx))]
[JsonSerializable(typeof(SuiteWindowState))]
[JsonSerializable(typeof(SuiteCapabilityDescriptor))]
[JsonSerializable(typeof(SuiteHelloRequest))]
[JsonSerializable(typeof(SuiteHelloResponse))]
[JsonSerializable(typeof(SuitePeerAvailability))]
[JsonSerializable(typeof(IReadOnlyList<SuitePeerAvailability>))]
[JsonSerializable(typeof(List<SuitePeerAvailability>))]
[JsonSerializable(typeof(SuiteAppearanceSnapshot))]
[JsonSerializable(typeof(SuiteIslandBoundsSnapshot))]
[JsonSerializable(typeof(SuiteLessonsSnapshot))]
[JsonSerializable(typeof(SuiteZOrderPlacementResult))]
[JsonSerializable(typeof(SuiteZOrderBatchDirective))]
[JsonSerializable(typeof(SuiteZOrderRegisterRequest))]
[JsonSerializable(typeof(SuiteZOrderUpdateRequest))]
[JsonSerializable(typeof(SuiteZOrderUnregisterRequest))]
[JsonSerializable(typeof(SuitePingResponse))]
[JsonSerializable(typeof(SuiteWriterAuthRequest))]
[JsonSerializable(typeof(SuiteWriterAuthResponse))]
[JsonSerializable(typeof(SuiteScheduleEntry))]
[JsonSerializable(typeof(SuiteTodayScheduleSnapshot))]
[JsonSerializable(typeof(SuiteSubjectInfo))]
[JsonSerializable(typeof(IReadOnlyList<SuiteSubjectInfo>))]
[JsonSerializable(typeof(List<SuiteSubjectInfo>))]
[JsonSerializable(typeof(SuiteProfileSummarySnapshot))]
[JsonSerializable(typeof(SuiteExactTimeSnapshot))]
[JsonSerializable(typeof(SuiteWeatherSnapshot))]
[JsonSerializable(typeof(SuiteNotifyRequest))]
[JsonSerializable(typeof(SuiteNotifyResponse))]
[JsonSerializable(typeof(SuiteSpeechSpeakRequest))]
[JsonSerializable(typeof(SuiteSpeechSpeakResponse))]
[JsonSerializable(typeof(SuiteUriNavigateRequest))]
[JsonSerializable(typeof(SuiteUriNavigateResponse))]
[JsonSerializable(typeof(SuiteAuthVerifyRequest))]
[JsonSerializable(typeof(SuiteAuthVerifyResponse))]
[JsonSerializable(typeof(SuiteAutomationEmitEventRequest))]
[JsonSerializable(typeof(SuiteAutomationReportStateRequest))]
[JsonSerializable(typeof(SuiteInvokeByCapabilityRequest))]
[JsonSerializable(typeof(SuiteInvokeByCapabilityResponse))]
[JsonSerializable(typeof(SuiteActionInvokeRequest))]
[JsonSerializable(typeof(SuiteActionInvokeResponse))]
[JsonSerializable(typeof(SuiteConfigSnapshot))]
[JsonSerializable(typeof(SuiteConfigPatchRequest))]
[JsonSerializable(typeof(SuiteConfigPatchResponse))]
[JsonSerializable(typeof(SuiteBackupPrepareResponse))]
[JsonSerializable(typeof(SuiteLifecyclePrepareRequest))]
[JsonSerializable(typeof(SuiteLifecyclePrepareResponse))]
[JsonSerializable(typeof(SuiteScheduleByDateRequest))]
[JsonSerializable(typeof(SuiteWeatherDailyEntry))]
[JsonSerializable(typeof(SuiteWeatherAlertInfo))]
[JsonSerializable(typeof(SuiteWeatherForecastSnapshot))]
[JsonSerializable(typeof(SuiteAudioPlayRequest))]
[JsonSerializable(typeof(SuiteAudioPlayResponse))]
[JsonSerializable(typeof(SuiteForegroundWindowSnapshot))]
[JsonSerializable(typeof(SuiteNotificationStateSnapshot))]
[JsonSerializable(typeof(SuiteWorkflowSummary))]
[JsonSerializable(typeof(IReadOnlyList<SuiteWorkflowSummary>))]
[JsonSerializable(typeof(List<SuiteWorkflowSummary>))]
[JsonSerializable(typeof(SuiteEmitSignalRequest))]
[JsonSerializable(typeof(SuiteHostAppInfoSnapshot))]
[JsonSerializable(typeof(SuiteRegistryDocument))]
[JsonSerializable(typeof(SuiteRegistryEntry))]
[JsonSerializable(typeof(SuiteSettingsSchema))]
[JsonSerializable(typeof(SuiteSettingsSection))]
[JsonSerializable(typeof(SuiteSettingsItem))]
[JsonSerializable(typeof(SuiteSettingsSelectOption))]
[JsonSerializable(typeof(Dictionary<string, JsonElement>))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(Dictionary<string, string?>))]
[JsonSerializable(typeof(JsonElement))]
public partial class SuiteJsonContext : JsonSerializerContext;

public static class SuiteJsonSerializer
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
        TypeInfoResolver = SuiteJsonContext.Default
    };

    public static JsonSerializerOptions IndentedOptions { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        TypeInfoResolver = SuiteJsonContext.Default
    };

    public static JsonElement? SerializeToElement<T>(T value)
    {
        if (value is null)
        {
            return null;
        }

        return JsonSerializer.SerializeToElement(value, Options);
    }

    public static T? Deserialize<T>(JsonElement? element)
    {
        if (element is null || element.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return default;
        }

        return element.Value.Deserialize<T>(Options);
    }
}
