using System.Text.Json;
using System.Text.Json.Nodes;
using ClassIsland.Suite.Protocol.Models;
using ClassIsland.Suite.Protocol.Rpc;

namespace ClassIsland.Suite.Protocol.Storage;

/// <summary>
/// 由 <see cref="SuiteFileLock"/> 保护的单向真相源配置与附属文件（storageTarget）读写器，
/// 同时支持在线对端落盘与离线宿主带版本号（Revision）乐观并发直写。
/// </summary>
public sealed class SuiteSettingsFileStore
{
    public const string DefaultSettingsFileName = "settings.json";
    private const string RevisionPropertyName = "_revision";

    public string DataDirectory { get; }
    public string SettingsFilePath { get; }

    public SuiteSettingsFileStore(string dataDirectory, string settingsFileName = DefaultSettingsFileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        DataDirectory = Path.GetFullPath(dataDirectory);
        SettingsFilePath = Path.Combine(DataDirectory, settingsFileName);
    }

    public async Task<SuiteConfigSnapshot> ReadSnapshotAsync(
        IReadOnlyDictionary<string, string>? storageTargets = null,
        CancellationToken cancellationToken = default)
    {
        await using var fileLock = await SuiteFileLock.AcquireAsync(DataDirectory, cancellationToken: cancellationToken).ConfigureAwait(false);
        return await ReadSnapshotUnlockedAsync(storageTargets, cancellationToken).ConfigureAwait(false);
    }

    public async Task<SuiteConfigPatchResponse> ApplyPatchAsync(
        SuiteConfigPatchRequest request,
        IReadOnlyDictionary<string, string>? storageTargets = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var fileLock = await SuiteFileLock.AcquireAsync(DataDirectory, cancellationToken: cancellationToken).ConfigureAwait(false);

        var root = await ReadSettingsObjectUnlockedAsync(cancellationToken).ConfigureAwait(false);
        var currentRevision = root[RevisionPropertyName]?.GetValue<long>() ?? 0L;
        if (request.BaseRevision > 0 && request.BaseRevision != currentRevision)
        {
            throw new SuiteRpcException(
                SuiteErrorCodes.ConfigRevisionConflict,
                $"Configuration revision conflict: expected {request.BaseRevision}, actual {currentRevision}.");
        }

        var updatedKeys = new List<string>(request.Patch.Count);
        var auxiliaryWrites = new List<(string TargetPath, string Content)>();

        foreach (var (key, value) in request.Patch)
        {
            if (storageTargets is not null &&
                storageTargets.TryGetValue(key, out var targetSpec) &&
                !string.IsNullOrWhiteSpace(targetSpec))
            {
                var targetPath = ResolveSafeStorageTargetPath(targetSpec);
                var textValue = value.ValueKind == JsonValueKind.String
                    ? value.GetString() ?? string.Empty
                    : value.GetRawText();
                auxiliaryWrites.Add((targetPath, textValue));
                updatedKeys.Add(key);
            }
            else
            {
                root[key] = JsonNode.Parse(value.GetRawText());
                updatedKeys.Add(key);
            }
        }

        var nextRevision = currentRevision + 1;
        root[RevisionPropertyName] = nextRevision;

        foreach (var (targetPath, content) in auxiliaryWrites)
        {
            await SuiteAtomicFileStore.WriteAllTextAtomicAsync(targetPath, content, cancellationToken).ConfigureAwait(false);
        }

        var serialized = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        await SuiteAtomicFileStore.WriteAllTextAtomicAsync(SettingsFilePath, serialized, cancellationToken).ConfigureAwait(false);

        return new SuiteConfigPatchResponse(nextRevision, updatedKeys);
    }

    private async Task<SuiteConfigSnapshot> ReadSnapshotUnlockedAsync(
        IReadOnlyDictionary<string, string>? storageTargets,
        CancellationToken cancellationToken)
    {
        var root = await ReadSettingsObjectUnlockedAsync(cancellationToken).ConfigureAwait(false);
        var revision = root[RevisionPropertyName]?.GetValue<long>() ?? 0L;
        var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

        foreach (var kv in root)
        {
            if (string.Equals(kv.Key, RevisionPropertyName, StringComparison.Ordinal) || kv.Value is null)
            {
                continue;
            }

            using var doc = JsonDocument.Parse(kv.Value.ToJsonString());
            values[kv.Key] = doc.RootElement.Clone();
        }

        if (storageTargets is not null)
        {
            foreach (var (key, targetSpec) in storageTargets)
            {
                if (string.IsNullOrWhiteSpace(targetSpec))
                {
                    continue;
                }

                var targetPath = ResolveSafeStorageTargetPath(targetSpec);
                var text = File.Exists(targetPath)
                    ? await File.ReadAllTextAsync(targetPath, cancellationToken).ConfigureAwait(false)
                    : string.Empty;
                values[key] = JsonSerializer.SerializeToElement(text, SuiteJsonSerializer.Options);
            }
        }

        return new SuiteConfigSnapshot(revision, values);
    }

    private async Task<JsonObject> ReadSettingsObjectUnlockedAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(SettingsFilePath))
        {
            return new JsonObject();
        }

        try
        {
            var raw = await File.ReadAllTextAsync(SettingsFilePath, cancellationToken).ConfigureAwait(false);
            return JsonNode.Parse(raw) as JsonObject ?? new JsonObject();
        }
        catch (JsonException)
        {
            return new JsonObject();
        }
    }

    /// <summary>
    /// 解析声明式 storageTarget 路径（如 <c>roster:default</c> -> <c>rosters/default.txt</c>），
    /// 并严格阻断跳出 <see cref="DataDirectory"/> 的路径穿越。
    /// </summary>
    public string ResolveSafeStorageTargetPath(string targetSpec)
    {
        string relativePath;
        if (targetSpec.StartsWith("roster:", StringComparison.OrdinalIgnoreCase))
        {
            var rosterName = SanitizeSingleSegment(targetSpec["roster:".Length..]);
            relativePath = Path.Combine("rosters", $"{rosterName}.txt");
        }
        else if (targetSpec.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        {
            relativePath = targetSpec["file:".Length..];
        }
        else
        {
            throw new SuiteRpcException(
                SuiteErrorCodes.ConfigValidationFailed,
                $"Unsupported storageTarget specification '{targetSpec}'.");
        }

        var fullPath = Path.GetFullPath(Path.Combine(DataDirectory, relativePath));
        var normalizedRoot = DataDirectory.EndsWith(Path.DirectorySeparatorChar)
            ? DataDirectory
            : DataDirectory + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new SuiteRpcException(
                SuiteErrorCodes.ConfigValidationFailed,
                $"storageTarget '{targetSpec}' escapes the suite data directory.");
        }

        return fullPath;
    }

    private static string SanitizeSingleSegment(string segment)
    {
        if (string.IsNullOrWhiteSpace(segment) ||
            segment.Contains('/') ||
            segment.Contains('\\') ||
            segment.Contains("..", StringComparison.Ordinal))
        {
            throw new SuiteRpcException(
                SuiteErrorCodes.ConfigValidationFailed,
                $"Invalid storageTarget segment '{segment}'.");
        }

        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            if (segment.Contains(invalid))
            {
                throw new SuiteRpcException(
                    SuiteErrorCodes.ConfigValidationFailed,
                    $"Invalid filename character in storageTarget '{segment}'.");
            }
        }

        return segment;
    }
}
