using System.Text.Json;

namespace ClassIsland.Suite.Protocol.Models;

public sealed record SuiteSettingsSchema(
    int SchemaVersion,
    string AppId,
    IReadOnlyList<SuiteSettingsSection> Sections);

public sealed record SuiteSettingsSection(
    string Id,
    IReadOnlyDictionary<string, string> Title,
    IReadOnlyDictionary<string, string>? Description,
    IReadOnlyList<SuiteSettingsItem> Items);

public sealed record SuiteSettingsItem(
    string Key,
    string Type,
    IReadOnlyDictionary<string, string> Title,
    IReadOnlyDictionary<string, string>? Description = null,
    string? StorageTarget = null,
    bool HotApply = true,
    double? Minimum = null,
    double? Maximum = null,
    double? Step = null,
    JsonElement? DefaultValue = null,
    IReadOnlyList<SuiteSettingsSelectOption>? Options = null,
    IReadOnlyList<SuiteSettingsItem>? Children = null,
    IReadOnlyList<IReadOnlyDictionary<string, string>>? ConfirmSteps = null);

public sealed record SuiteSettingsSelectOption(
    string Value,
    IReadOnlyDictionary<string, string> Label);
