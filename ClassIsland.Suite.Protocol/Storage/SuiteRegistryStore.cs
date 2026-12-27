using System.Text.Json;
using ClassIsland.Suite.Protocol.Models;

namespace ClassIsland.Suite.Protocol.Storage;

/// <summary>
/// 管理 <c>%LOCALAPPDATA%\ClassIsland\Suites\registry.json</c> 的加锁原子读写。
/// </summary>
public sealed class SuiteRegistryStore
{
    public string RegistryFilePath { get; }

    public SuiteRegistryStore(string? registryFilePath = null)
    {
        RegistryFilePath = registryFilePath ?? SuiteProtocolConstants.GetDefaultRegistryFilePath();
    }

    public async Task<SuiteRegistryDocument> LoadAsync(CancellationToken cancellationToken = default)
    {
        var dir = Path.GetDirectoryName(RegistryFilePath)!;
        if (!File.Exists(RegistryFilePath))
        {
            return SuiteRegistryDocument.CreateEmpty();
        }

        await using var fileLock = await SuiteFileLock.AcquireAsync(dir, cancellationToken: cancellationToken).ConfigureAwait(false);
        return await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpsertAsync(SuiteRegistryEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var dir = Path.GetDirectoryName(RegistryFilePath)!;
        await using var fileLock = await SuiteFileLock.AcquireAsync(dir, cancellationToken: cancellationToken).ConfigureAwait(false);

        var doc = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
        var normalized = entry with { UpdatedAtUtc = DateTimeOffset.UtcNow };
        doc.Suites[entry.AppId] = normalized;

        var bytes = JsonSerializer.SerializeToUtf8Bytes(doc, SuiteJsonSerializer.IndentedOptions);
        await SuiteAtomicFileStore.WriteAllBytesAtomicAsync(RegistryFilePath, bytes, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> RemoveAsync(string appId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appId);
        var dir = Path.GetDirectoryName(RegistryFilePath)!;
        if (!File.Exists(RegistryFilePath))
        {
            return false;
        }

        await using var fileLock = await SuiteFileLock.AcquireAsync(dir, cancellationToken: cancellationToken).ConfigureAwait(false);
        var doc = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
        if (!doc.Suites.Remove(appId))
        {
            return false;
        }

        var bytes = JsonSerializer.SerializeToUtf8Bytes(doc, SuiteJsonSerializer.IndentedOptions);
        await SuiteAtomicFileStore.WriteAllBytesAtomicAsync(RegistryFilePath, bytes, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async Task<SuiteRegistryDocument> ReadUnlockedAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(RegistryFilePath))
        {
            return SuiteRegistryDocument.CreateEmpty();
        }

        try
        {
            var bytes = await File.ReadAllBytesAsync(RegistryFilePath, cancellationToken).ConfigureAwait(false);
            var parsed = JsonSerializer.Deserialize<SuiteRegistryDocument>(bytes, SuiteJsonSerializer.Options);
            if (parsed is null)
            {
                return SuiteRegistryDocument.CreateEmpty();
            }

            return new SuiteRegistryDocument(
                parsed.SchemaVersion <= 0 ? 1 : parsed.SchemaVersion,
                new Dictionary<string, SuiteRegistryEntry>(parsed.Suites, StringComparer.OrdinalIgnoreCase));
        }
        catch (JsonException)
        {
            return SuiteRegistryDocument.CreateEmpty();
        }
    }
}
