using System.Diagnostics;

#if Platforms_Windows
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using ClassIsland.Launcher.Helpers;
#endif

#if Platforms_Linux
using Mono.Unix;
#endif

// 获取对应平台的可执行文件路径
string executableName;
if (OperatingSystem.IsWindows())
{
    executableName = "ClassFabric.Desktop.exe";
} else if (OperatingSystem.IsLinux())
{
    executableName = "ClassFabric.Desktop";
}
else
{
    ShowError("ClassFabric 正在不支持的平台上运行，无法继续。");
    return 1;
}

var root = Path.GetFullPath(Path.GetDirectoryName(Environment.ProcessPath) ?? "");
var installations = Directory.GetDirectories(root)
    .Where(x => Path.GetFileName(x).StartsWith("app") &&
                !(File.Exists(Path.Combine(x, ".destroy")) || File.Exists(Path.Combine(x, ".partial"))) &&
                File.Exists(Path.Combine(x, executableName)))
    .OrderBy(x => File.Exists(Path.Combine(x, ".current")) ? 1 : 0)
    .ThenByDescending(x => ParseDeploymentKey(Path.GetFileName(x)).Version)
    .ThenByDescending(x => ParseDeploymentKey(Path.GetFileName(x)).Number)
    .ToList();
var installation = installations.FirstOrDefault();

if (installation == null)
{
    ShowError("找不到有效的 ClassFabric 版本，可能是安装已损坏。请在 https://classisland.tech/download 重新下载并安装 ClassFabric。");
    return 1;
}

#if Platforms_Windows
if (File.Exists(Path.Combine(root, "Debug_MultiInstancesMode")))
{
    var result = TaskDialogHelper.ShowCommands(
        installations.Select(Path.GetFileName).ToList()!,
        title: "ClassFabric",
        mainInstruction: "要开始了呦",
        content: "选择要启动的 ClassFabric 实例"
    );

    if (result == null)
    {
        return 1;
    }
    installation = installations[result.Value.Index];
}
#endif

var exePath = Path.Combine(Path.Combine(installation, executableName));

// 自动添加可执行权限，防止出现无法运行的问题 https://github.com/ClassIsland/ClassIsland/issues/1212
#if Platforms_Linux
try
{
    var unixFileInfo = new UnixFileInfo(exePath);
    unixFileInfo.FileAccessPermissions |= FileAccessPermissions.UserExecute | FileAccessPermissions.GroupExecute |
                                      FileAccessPermissions.OtherExecute;
}
catch (Exception e)
{
    Console.Error.WriteLine($"无法设置可执行文件 {exePath} 的执行权限，可能导致应用无法启动：{e}");
}

#endif

var startInfo = new ProcessStartInfo()
{
    FileName = exePath,
    WorkingDirectory = root
};
foreach (var i in args)
{
    startInfo.ArgumentList.Add(i);
}
startInfo.EnvironmentVariables["ClassIsland_PackageRoot"] = root;  // 防止因环境变量已设置导致启动器崩溃
Process.Start(startInfo);

return 0;

void ShowError(string message)
{
#if Platforms_Windows
    PInvoke.MessageBox(HWND.Null, message,
        "ClassFabric", MESSAGEBOX_STYLE.MB_APPLMODAL | MESSAGEBOX_STYLE.MB_ICONSTOP);
#else
    Console.Error.WriteLine(message);
#endif
}

// 解析形如 app-2.1.1.6-0 或 app-2.1.1.6-rc.1-0 的部署目录名：先从末尾剥离部署序号，再按 SemVer 比较。
static (LauncherSemVer Version, int Number) ParseDeploymentKey(string dirName)
{
    const string prefix = "app-";
    if (!dirName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
    {
        return (LauncherSemVer.Zero, 0);
    }

    var body = dirName[prefix.Length..];
    var number = 0;
    var lastDash = body.LastIndexOf('-');
    if (lastDash > 0 && int.TryParse(body[(lastDash + 1)..], out var parsedNumber))
    {
        number = parsedNumber;
        body = body[..lastDash];
    }

    return (LauncherSemVer.ParseOrZero(body), number);
}

readonly struct LauncherSemVer : IComparable<LauncherSemVer>
{
    public static readonly LauncherSemVer Zero = new(new Version(0, 0, 0, 0), []);
    private readonly Version _core;
    private readonly string[] _prerelease;

    private LauncherSemVer(Version core, string[] prerelease)
    {
        _core = core;
        _prerelease = prerelease;
    }

    public static LauncherSemVer ParseOrZero(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return Zero;

        var trimmed = text.Trim().TrimStart('v', 'V');
        var dash = trimmed.IndexOf('-');
        var corePart = dash >= 0 ? trimmed[..dash] : trimmed;
        var prePart = dash >= 0 ? trimmed[(dash + 1)..] : "";

        if (!Version.TryParse(corePart, out var parsed))
            return Zero;

        var normalized = new Version(
            parsed.Major,
            parsed.Minor,
            Math.Max(0, parsed.Build),
            Math.Max(0, parsed.Revision));
        var parts = string.IsNullOrWhiteSpace(prePart) ? [] : prePart.Split('.');
        return new LauncherSemVer(normalized, parts);
    }

    public int CompareTo(LauncherSemVer other)
    {
        var cmp = _core.CompareTo(other._core);
        if (cmp != 0) return cmp;

        var leftHasPre = _prerelease is { Length: > 0 };
        var rightHasPre = other._prerelease is { Length: > 0 };
        if (!leftHasPre && !rightHasPre) return 0;
        if (!leftHasPre) return 1;
        if (!rightHasPre) return -1;

        var min = Math.Min(_prerelease.Length, other._prerelease.Length);
        for (var i = 0; i < min; i++)
        {
            var lNum = ulong.TryParse(_prerelease[i], out var lv);
            var rNum = ulong.TryParse(other._prerelease[i], out var rv);
            var partCmp = (lNum, rNum) switch
            {
                (true, true) => lv.CompareTo(rv),
                (true, false) => -1,
                (false, true) => 1,
                _ => StringComparer.OrdinalIgnoreCase.Compare(_prerelease[i], other._prerelease[i])
            };
            if (partCmp != 0) return partCmp;
        }

        return _prerelease.Length.CompareTo(other._prerelease.Length);
    }
}
