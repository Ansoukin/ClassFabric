using System.Text.Json;

namespace ClassIsland.Suite.Protocol.Models;

public sealed record SuiteScheduleEntry(
    string SubjectId,
    string SubjectName,
    string SubjectInitial,
    string? TeacherName,
    string? Location,
    string StartTime,
    string EndTime,
    int TimeType,
    bool IsCurrent);

public sealed record SuiteTodayScheduleSnapshot(
    string DateIso,
    string? ClassPlanName,
    bool IsClassPlanEnabled,
    IReadOnlyList<SuiteScheduleEntry> Entries);

public sealed record SuiteSubjectInfo(
    string Id,
    string Name,
    string Initial,
    string? TeacherName,
    string? Location,
    bool IsOutdoor,
    string? ColorHex);

public sealed record SuiteProfileSummarySnapshot(
    string ProfilePath,
    string ProfileName,
    int SubjectCount,
    int ClassPlanCount,
    int TimeLayoutCount,
    bool IsTrusted);

public sealed record SuiteExactTimeSnapshot(
    DateTimeOffset LocalTime,
    DateTimeOffset UtcTime,
    double TimeOffsetSeconds,
    double DebugTimeOffsetSeconds,
    string SyncStatusMessage);

public sealed record SuiteWeatherSnapshot(
    bool IsRefreshed,
    string CityId,
    string CityName,
    string WeatherCode,
    string WeatherText,
    string TemperatureValue,
    string TemperatureUnit,
    string HumidityValue,
    string HumidityUnit,
    DateTimeOffset? UpdatedAtLocal,
    int ActiveAlertCount);

public sealed record SuiteNotifyRequest(
    string Title,
    string? Message = null,
    int DurationMs = 4000,
    bool EnableSpeech = false,
    string? SpeechText = null);

public sealed record SuiteNotifyResponse(bool Accepted, string? Reason = null);

public sealed record SuiteSpeechSpeakRequest(
    string Text,
    bool ClearQueueFirst = false);

public sealed record SuiteSpeechSpeakResponse(bool Accepted, string? Reason = null);

public sealed record SuiteUriNavigateRequest(string Uri);

public sealed record SuiteUriNavigateResponse(bool Navigated, string? Error = null);

public sealed record SuiteAuthVerifyRequest(string Level = "user");

public sealed record SuiteAuthVerifyResponse(bool Authorized, bool CredentialsConfigured);

public sealed record SuiteAutomationEmitEventRequest(
    string EventId,
    string? PayloadJson = null);

public sealed record SuiteAutomationReportStateRequest(
    IReadOnlyDictionary<string, string?> States);

public sealed record SuiteInvokeByCapabilityRequest(
    string CapabilityId,
    string? ArgsJson = null,
    bool AllowColdLaunch = false,
    int TimeoutMs = 3000);

public sealed record SuiteInvokeByCapabilityResponse(
    bool Succeeded,
    string? TargetAppId = null,
    string? ResultJson = null,
    string? Error = null);

public sealed record SuiteActionInvokeRequest(
    string ActionId,
    string? ArgsJson = null,
    bool IsRevert = false,
    int TimeoutMs = 3000);

public sealed record SuiteActionInvokeResponse(
    bool Succeeded,
    string? ResultJson = null,
    string? Error = null);

public sealed record SuiteConfigSnapshot(
    long Revision,
    IReadOnlyDictionary<string, JsonElement> Values);

public sealed record SuiteConfigPatchRequest(
    long BaseRevision,
    IReadOnlyDictionary<string, JsonElement> Patch);

public sealed record SuiteConfigPatchResponse(
    long NewRevision,
    IReadOnlyList<string> UpdatedKeys);

public sealed record SuiteBackupPrepareResponse(
    bool Ready,
    IReadOnlyList<string> IncludePatterns);

public sealed record SuiteLifecyclePrepareRequest(
    string Reason,
    int TimeoutMs = 5000);

public sealed record SuiteLifecyclePrepareResponse(
    bool Ready,
    string? RecoverySessionPath = null);

public sealed record SuiteScheduleByDateRequest(string DateIso);

public sealed record SuiteWeatherDailyEntry(
    int DayOffset,
    string WeatherFromCode,
    string WeatherFromText,
    string WeatherToCode,
    string WeatherToText,
    string TempMin,
    string TempMax,
    string? PrecipitationProbability);

public sealed record SuiteWeatherAlertInfo(
    string AlertId,
    string Title,
    string Type,
    string Level,
    string Detail,
    DateTimeOffset PublishedAtLocal);

public sealed record SuiteWeatherForecastSnapshot(
    string CityId,
    string CityName,
    IReadOnlyList<SuiteWeatherDailyEntry> Daily,
    IReadOnlyList<SuiteWeatherAlertInfo> Alerts);

public sealed record SuiteAudioPlayRequest(
    string FilePath,
    float Volume = 1.0f);

public sealed record SuiteAudioPlayResponse(
    bool Accepted,
    string? Reason = null);

public sealed record SuiteForegroundWindowSnapshot(
    long Hwnd,
    int ProcessId,
    string Title,
    string ClassName,
    bool IsMaximized,
    bool IsMinimized);

public sealed record SuiteNotificationStateSnapshot(
    bool IsNotificationEnabled,
    bool IsPlaying,
    int QueuedCount);

public sealed record SuiteWorkflowSummary(
    string Id,
    string Name,
    bool IsEnabled,
    bool IsConditionEnabled,
    int TriggerCount,
    int ActionCount);

public sealed record SuiteEmitSignalRequest(
    string SignalName,
    bool IsRevert = false);

public sealed record SuiteHostAppInfoSnapshot(
    string AppVersion,
    int ProtocolMajor,
    int ProtocolMinor,
    bool HostHasUIAccess,
    bool IsManagementEnabled,
    bool IsSafeMode,
    string LanguageCode,
    string AppRootDirectory,
    IReadOnlyList<string> SupportedFeatures);
