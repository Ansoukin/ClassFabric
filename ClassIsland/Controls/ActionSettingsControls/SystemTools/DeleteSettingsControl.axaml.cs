using System;
using System.IO;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Controls.Automation;
using ClassIsland.Core.Icons;
using ClassIsland.Models.Actions.SystemTools;

namespace ClassIsland.Controls.ActionSettingsControls.SystemTools;

/// <summary>
/// 删除文件或文件夹行动的第四代卡片设置界面。
/// 设置字段 <c>OperationType</c>（"文件" / "文件夹"）、<c>TargetPath</c> 保持不变。
/// </summary>
public partial class DeleteSettingsControl : ActionEditorBase<DeleteSettings>
{
    private const string TypeFile = "文件";
    private const string TypeFolder = "文件夹";

    private static readonly FilePickerFileType[] AllFileTypes =
    [
        new("所有文件") { Patterns = ["*"] }
    ];

    private bool _loading;

    public DeleteSettingsControl()
    {
        InitializeComponent();
        TargetPathInput.FileTypes = AllFileTypes;
        TypeTabs.SelectionChanged += (_, _) => OnTypeChanged();
        TargetPathInput.PropertyChanged += (_, e) =>
        {
            if (e.Property == PathBox.PathProperty) OnPathEdited();
        };
    }

    protected override void OnSettingsAttached()
    {
        Card.Glyph = FluentIcons.DeleteRegular;
        _loading = true;
        try
        {
            TypeTabs.SelectedIndex = Settings.OperationType == TypeFolder ? 1 : 0;
            TargetPathInput.Path = Settings.TargetPath;
        }
        finally
        {
            _loading = false;
        }

        SyncPathBoxMeta();
        RefreshView(writeBack: false);
    }

    private bool IsFolderMode => TypeTabs.SelectedIndex == 1;

    private void SyncPathBoxMeta()
    {
        var isFolder = IsFolderMode;
        PathLabel.Text = isFolder ? "目标文件夹路径" : "目标文件路径";
        TargetPathInput.Kind = isFolder ? PathKind.Folder : PathKind.File;
        TargetPathInput.Title = isFolder ? "选择要删除的文件夹" : "选择要删除的文件";
        TargetPathInput.Watermark = isFolder ? "请选择或输入要删除的文件夹路径" : "请选择或输入要删除的文件路径";
    }

    private void OnTypeChanged()
    {
        if (_loading) return;
        Settings.OperationType = IsFolderMode ? TypeFolder : TypeFile;
        SyncPathBoxMeta();
        RefreshView(writeBack: false);
    }

    private void OnPathEdited()
    {
        if (_loading) return;
        RefreshView(writeBack: true);
    }

    private void SwitchModeButton_OnClick(object? sender, RoutedEventArgs e)
    {
        var nextIndex = IsFolderMode ? 0 : 1;
        TypeTabs.SelectedIndex = nextIndex;
        // 切换模式后再尝试把当前输入框中原本因类型不匹配未写回的路径同步下去。
        RefreshView(writeBack: true);
    }

    private void RefreshView(bool writeBack)
    {
        var isFolder = IsFolderMode;
        var kindLabel = isFolder ? TypeFolder : TypeFile;
        var raw = (TargetPathInput.Path ?? "").Trim();

        RiskNotice.IsVisible = false;
        MismatchNotice.IsVisible = false;

        // 空值是新建条目的常态：中性引导，不标红制造焦虑。
        if (string.IsNullOrEmpty(raw))
        {
            if (writeBack) Settings.TargetPath = "";
            Card.Summary = "尚未选择删除目标";
            Card.IsInvalid = false;
            Echo.Set($"请选择要删除的{kindLabel}", "永久删除不会移入回收站，操作无法恢复");
            Note.Set(isFolder && !OperatingSystem.IsWindows()
                ? "文件夹删除依赖 Windows 的 rmdir 命令，当前操作系统暂不支持。"
                : null,
                NoteLevel.Warning);
            return;
        }

        if (HasInvalidPathCharacters(raw))
        {
            Card.Summary = "删除路径无效";
            Card.IsInvalid = true;
            Echo.Set("路径包含非法字符", "当前修改未保存，请检查路径拼写", NoteLevel.Error);
            Note.Set("路径中不能包含引号、尖括号或控制字符。", NoteLevel.Error);
            return;
        }

        if (IsRootPath(raw))
        {
            // 与 DeleteAction.cs 根目录守卫保持一致：禁止删除磁盘或共享根目录。
            Card.Summary = "不能删除根目录";
            Card.IsInvalid = true;
            Echo.Set("不能删除磁盘或共享根目录", "当前修改未保存，请选择具体的子文件或子文件夹", NoteLevel.Error);
            Note.Set("为了防止误删整盘数据，系统禁止将磁盘根目录设为删除目标。", NoteLevel.Error);
            return;
        }

        // 文件模式填了已存在的文件夹，或文件夹模式填了已存在的文件：提示并提供一键切换。
        if (!isFolder && Directory.Exists(raw))
        {
            Card.Summary = "目标类型不匹配";
            Card.IsInvalid = true;
            Echo.Set("该路径是文件夹，但当前模式为“删除文件”", "当前修改未保存，可切换为“删除文件夹”模式", NoteLevel.Error);
            MismatchNotice.Text = "检测到目标是一个文件夹，按“删除文件”执行会直接失败。";
            SwitchModeButton.Content = "切换为删除文件夹";
            MismatchNotice.IsVisible = true;
            Note.Set(null);
            return;
        }

        if (isFolder && File.Exists(raw))
        {
            Card.Summary = "目标类型不匹配";
            Card.IsInvalid = true;
            Echo.Set("该路径是文件，但当前模式为“删除文件夹”", "当前修改未保存，可切换为“删除文件”模式", NoteLevel.Error);
            MismatchNotice.Text = "检测到目标是一个普通文件，按“删除文件夹”执行会直接失败。";
            SwitchModeButton.Content = "切换为删除文件";
            MismatchNotice.IsVisible = true;
            Note.Set(null);
            return;
        }

        if (writeBack) Settings.TargetPath = raw;

        var trimmedDisplay = Path.TrimEndingDirectorySeparator(raw);
        var displayName = Path.GetFileName(trimmedDisplay);
        if (string.IsNullOrEmpty(displayName)) displayName = trimmedDisplay;

        Card.Summary = $"删除{kindLabel}：{displayName}";
        Card.IsInvalid = false;
        Echo.Set($"永久删除{kindLabel}「{displayName}」", raw);

        if (IsSensitiveSystemPath(trimmedDisplay))
        {
            RiskNotice.Level = NoteLevel.Warning;
            RiskNotice.Text = "目标位于系统关键目录，永久删除可能导致系统或已安装软件无法正常工作，请务必反复核对路径。";
            RiskNotice.IsVisible = true;
        }
        else if (isFolder)
        {
            RiskNotice.Level = NoteLevel.Warning;
            RiskNotice.Text = "将永久递归删除此文件夹及其中全部内容，不会移入回收站，无法撤销。";
            RiskNotice.IsVisible = true;
        }

        if (isFolder && !OperatingSystem.IsWindows())
        {
            Note.Set("文件夹删除依赖 Windows 的 rmdir 命令，在当前操作系统上执行会失败。", NoteLevel.Warning);
        }
        else if ((!isFolder && !File.Exists(raw)) || (isFolder && !Directory.Exists(raw)))
        {
            Note.Set($"当前电脑上未找到该{kindLabel}；如果触发时目标仍不存在，行动将会报错。", NoteLevel.Warning);
        }
        else
        {
            Note.Set("删除操作不会进入回收站，请确认目标不再需要。");
        }
    }

    private static bool HasInvalidPathCharacters(string path)
    {
        if (path.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return true;
        // 文件夹删除会拼接进 cmd 参数，双引号会导致参数逃逸。
        if (path.Contains('"')) return true;
        return false;
    }

    private static bool IsRootPath(string path)
    {
        try
        {
            var trimmed = Path.TrimEndingDirectorySeparator(path);
            if (!Path.IsPathRooted(trimmed)) return false;
            return new DirectoryInfo(trimmed).Parent == null;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsSensitiveSystemPath(string path)
    {
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            var full = Path.GetFullPath(path);
            string[] guarded =
            [
                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            ];
            foreach (var dir in guarded)
            {
                if (string.IsNullOrEmpty(dir)) continue;
                var norm = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir));
                if (string.Equals(full, norm, StringComparison.OrdinalIgnoreCase) ||
                    full.StartsWith(norm + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    // 用户目录下的子目录（如桌面/下载）不视作系统敏感目录，仅保护用户根本身与系统目录树。
                    if (string.Equals(norm, Path.TrimEndingDirectorySeparator(Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))), StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.Equals(full, norm, StringComparison.OrdinalIgnoreCase)) return true;
                        continue;
                    }

                    return true;
                }
            }
        }
        catch
        {
            return false;
        }

        return false;
    }
}
