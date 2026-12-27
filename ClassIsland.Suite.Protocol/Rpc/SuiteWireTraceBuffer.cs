using System.Text.Json;

namespace ClassIsland.Suite.Protocol.Rpc;

public sealed record SuiteWireTraceEntry(
    DateTimeOffset TimestampUtc,
    string ConnectionId,
    string? PeerAppId,
    string Direction,
    string Kind,
    string? Method,
    string? RequestId,
    int PayloadBytes,
    int? ErrorCode,
    double? DurationMs,
    string Summary);

/// <summary>
/// 线程安全的固定容量脱敏环形帧追踪缓冲，供 DevPortal 实时诊断使用。
/// </summary>
public sealed class SuiteWireTraceBuffer
{
    private static readonly string[] SensitiveTokens =
    [
        "token",
        "authorization",
        "credential",
        "password",
        "secret"
    ];

    private readonly object _gate = new();
    private readonly SuiteWireTraceEntry[] _entries;
    private int _head;
    private int _count;
    private long _version;

    /// <summary>
    /// 每次写入或清空递增的单调版本号，便于诊断视图跳过无变化刷新。
    /// </summary>
    public long Version => Volatile.Read(ref _version);

    public SuiteWireTraceBuffer(int capacity = 200)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _entries = new SuiteWireTraceEntry[capacity];
    }

    public void Record(SuiteWireTraceEntry entry)
    {
        lock (_gate)
        {
            _entries[_head] = entry;
            _head = (_head + 1) % _entries.Length;
            if (_count < _entries.Length)
            {
                _count++;
            }

            Interlocked.Increment(ref _version);
        }
    }

    public IReadOnlyList<SuiteWireTraceEntry> Snapshot()
    {
        lock (_gate)
        {
            var result = new List<SuiteWireTraceEntry>(_count);
            var start = (_head - _count + _entries.Length) % _entries.Length;
            for (var i = 0; i < _count; i++)
            {
                result.Add(_entries[(start + i) % _entries.Length]);
            }

            return result;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            Array.Clear(_entries);
            _head = 0;
            _count = 0;
            Interlocked.Increment(ref _version);
        }
    }

    public static string RedactSummary(string? method, JsonElement? payload, int maxLength = 220)
    {
        if (method != null && ContainsSensitiveKeyword(method))
        {
            return "<redacted>";
        }

        if (payload is null || payload.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return string.Empty;
        }

        var raw = payload.Value.GetRawText();
        if (ContainsSensitiveKeyword(raw))
        {
            return "<redacted-payload>";
        }

        return raw.Length <= maxLength ? raw : $"{raw[..maxLength]}...";
    }

    private static bool ContainsSensitiveKeyword(string text)
    {
        foreach (var token in SensitiveTokens)
        {
            if (text.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
