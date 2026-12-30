namespace ClassIsland.Suite.Protocol.Models;

public sealed record SuiteRegistryDocument(
    int SchemaVersion,
    Dictionary<string, SuiteRegistryEntry> Suites)
{
    public static SuiteRegistryDocument CreateEmpty() => new(1, new Dictionary<string, SuiteRegistryEntry>(StringComparer.OrdinalIgnoreCase));
}

public sealed record SuiteRegistryEntry(
    string AppId,
    string DisplayName,
    string Version,
    string InstallDir,
    string ExecutablePath,
    string? UiAccessExecutablePath,
    string DataDir,
    string? SettingsSchemaPath,
    bool InstalledViaAllInOne,
    IReadOnlyList<string> ProvidedCapabilities,
    IReadOnlyDictionary<string, string>? QuickLaunchArgs,
    IReadOnlyList<string>? BackupInclude,
    DateTimeOffset UpdatedAtUtc,
    string? IconPath = null);
