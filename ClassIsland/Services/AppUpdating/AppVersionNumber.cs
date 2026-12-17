using System;
using System.Collections.Generic;
using System.Globalization;

namespace ClassIsland.Services.AppUpdating;

/// <summary>
/// 发布阶段，按稳定度递增排序：Alpha &lt; Beta &lt; RC &lt; Stable。
/// </summary>
internal enum ReleaseStage
{
    Alpha = 0,
    Beta = 1,
    Rc = 2,
    Stable = 3
}

/// <summary>
/// 支持四段数字主版本加 SemVer 2.0 预发布后缀的版本号值类型，例如
/// <c>2.1.1.6</c>、<c>2.1.1.6-alpha.1</c>、<c>2.1.1.6-beta.2</c>、<c>2.1.1.6-rc.1</c>。
/// 比较规则：先比四段数字；同数字下正式版大于任何预发布版；同为预发布版时逐段比较标识符，
/// 数字段按数值比较，且兼容无点分隔的自然数字尾缀（如 rc2 &lt; rc10）。
/// </summary>
internal readonly struct AppVersionNumber : IComparable<AppVersionNumber>, IEquatable<AppVersionNumber>
{
    private readonly string[] _prereleaseParts;

    public Version CoreVersion { get; }
    public string Prerelease { get; }
    public bool IsPrerelease => !string.IsNullOrEmpty(Prerelease);
    public ReleaseStage Stage { get; }
    public string NormalizedString { get; }

    public static readonly AppVersionNumber Zero = new(new Version(0, 0, 0, 0), string.Empty, []);

    private AppVersionNumber(Version coreVersion, string prerelease, string[] prereleaseParts)
    {
        CoreVersion = coreVersion;
        Prerelease = prerelease;
        _prereleaseParts = prereleaseParts;
        Stage = ClassifyStage(prereleaseParts);
        NormalizedString = string.IsNullOrEmpty(prerelease)
            ? coreVersion.ToString()
            : $"{coreVersion}-{prerelease}";
    }

    public static bool TryParse(string? raw, out AppVersionNumber result)
    {
        result = Zero;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var text = raw.Trim().TrimStart('v', 'V');
        if (text.Length == 0)
        {
            return false;
        }

        // SemVer 2.0：+ 之后的构建元数据不参与版本大小比较。
        var plusIndex = text.IndexOf('+');
        if (plusIndex >= 0)
        {
            text = text[..plusIndex];
        }

        string coreText;
        string prereleaseText = string.Empty;
        var dashIndex = text.IndexOf('-');
        if (dashIndex >= 0)
        {
            coreText = text[..dashIndex];
            prereleaseText = text[(dashIndex + 1)..];
            if (string.IsNullOrWhiteSpace(prereleaseText))
            {
                return false;
            }
        }
        else
        {
            coreText = text;
        }

        if (!Version.TryParse(coreText, out var parsedCore))
        {
            return false;
        }

        // 统一规整为 4 段版本号，避免 2.1.1 (Revision=-1) 与 2.1.1.0 比较失真。
        var normalizedCore = new Version(
            parsedCore.Major,
            parsedCore.Minor,
            Math.Max(0, parsedCore.Build),
            Math.Max(0, parsedCore.Revision));

        string[] parts = [];
        if (!string.IsNullOrEmpty(prereleaseText))
        {
            parts = prereleaseText.Split('.');
            foreach (var part in parts)
            {
                if (string.IsNullOrWhiteSpace(part))
                {
                    return false;
                }
            }
        }

        result = new AppVersionNumber(normalizedCore, prereleaseText, parts);
        return true;
    }

    public int CompareTo(AppVersionNumber other)
    {
        var coreCmp = CoreVersion.CompareTo(other.CoreVersion);
        if (coreCmp != 0)
        {
            return coreCmp;
        }

        if (!IsPrerelease && !other.IsPrerelease)
        {
            return 0;
        }

        // 同四段主版本号：正式版始终高于预发布版（如 2.1.1.6-rc.1 < 2.1.1.6）。
        if (!IsPrerelease)
        {
            return 1;
        }

        if (!other.IsPrerelease)
        {
            return -1;
        }

        var leftParts = _prereleaseParts ?? [];
        var rightParts = other._prereleaseParts ?? [];
        var count = Math.Min(leftParts.Length, rightParts.Length);
        for (var i = 0; i < count; i++)
        {
            var cmp = CompareIdentifier(leftParts[i], rightParts[i]);
            if (cmp != 0)
            {
                return cmp;
            }
        }

        return leftParts.Length.CompareTo(rightParts.Length);
    }

    private static int CompareIdentifier(string left, string right)
    {
        var leftIsNum = ulong.TryParse(left, NumberStyles.None, CultureInfo.InvariantCulture, out var leftNum);
        var rightIsNum = ulong.TryParse(right, NumberStyles.None, CultureInfo.InvariantCulture, out var rightNum);

        if (leftIsNum && rightIsNum)
        {
            return leftNum.CompareTo(rightNum);
        }

        // SemVer 2.0：纯数字标识符优先级低于非数字标识符。
        if (leftIsNum)
        {
            return -1;
        }

        if (rightIsNum)
        {
            return 1;
        }

        // 对同一标识符内的数字/字母分段做自然比较，兼容 rc2 < rc10 这类无点写法。
        var leftTokens = TokenizeNatural(left);
        var rightTokens = TokenizeNatural(right);
        var minCount = Math.Min(leftTokens.Count, rightTokens.Count);
        for (var i = 0; i < minCount; i++)
        {
            var lt = leftTokens[i];
            var rt = rightTokens[i];
            var ltNum = ulong.TryParse(lt, NumberStyles.None, CultureInfo.InvariantCulture, out var lVal);
            var rtNum = ulong.TryParse(rt, NumberStyles.None, CultureInfo.InvariantCulture, out var rVal);
            var cmp = (ltNum && rtNum)
                ? lVal.CompareTo(rVal)
                : StringComparer.OrdinalIgnoreCase.Compare(lt, rt);
            if (cmp != 0)
            {
                return cmp;
            }
        }

        return leftTokens.Count.CompareTo(rightTokens.Count);
    }

    private static List<string> TokenizeNatural(string value)
    {
        var tokens = new List<string>();
        if (value.Length == 0)
        {
            return tokens;
        }

        var start = 0;
        var isDigit = char.IsAsciiDigit(value[0]);
        for (var i = 1; i < value.Length; i++)
        {
            var currentDigit = char.IsAsciiDigit(value[i]);
            if (currentDigit != isDigit)
            {
                tokens.Add(value[start..i]);
                start = i;
                isDigit = currentDigit;
            }
        }

        tokens.Add(value[start..]);
        return tokens;
    }

    private static ReleaseStage ClassifyStage(string[] parts)
    {
        if (parts.Length == 0)
        {
            return ReleaseStage.Stable;
        }

        var head = parts[0].ToLowerInvariant();
        if (head == "rc" || (head.StartsWith("rc", StringComparison.Ordinal) && head.Length > 2 && char.IsAsciiDigit(head[2])))
        {
            return ReleaseStage.Rc;
        }

        if (head == "beta" || head == "pre" || head == "preview" ||
            (head.StartsWith("beta", StringComparison.Ordinal) && head.Length > 4 && char.IsAsciiDigit(head[4])) ||
            (head.StartsWith("pre", StringComparison.Ordinal) && head.Length > 3 && char.IsAsciiDigit(head[3])))
        {
            return ReleaseStage.Beta;
        }

        return ReleaseStage.Alpha;
    }

    public bool Equals(AppVersionNumber other) => CompareTo(other) == 0;
    public override bool Equals(object? obj) => obj is AppVersionNumber other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(CoreVersion, Prerelease.ToLowerInvariant());
    public override string ToString() => NormalizedString;

    public static bool operator ==(AppVersionNumber left, AppVersionNumber right) => left.Equals(right);
    public static bool operator !=(AppVersionNumber left, AppVersionNumber right) => !left.Equals(right);
    public static bool operator <(AppVersionNumber left, AppVersionNumber right) => left.CompareTo(right) < 0;
    public static bool operator >(AppVersionNumber left, AppVersionNumber right) => left.CompareTo(right) > 0;
    public static bool operator <=(AppVersionNumber left, AppVersionNumber right) => left.CompareTo(right) <= 0;
    public static bool operator >=(AppVersionNumber left, AppVersionNumber right) => left.CompareTo(right) >= 0;
}
