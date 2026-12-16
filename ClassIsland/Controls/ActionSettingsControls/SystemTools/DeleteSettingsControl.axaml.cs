using System;
using System.IO;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ClassIsland.Assets.Localization.Controls.AutomationActions;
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
        new(Localization.AllFilesFilter) { Patterns = ["*"] }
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
        PathLabel.Text = isFolder ? Localization.DeleteFolderPathLabel : Localization.DeleteFilePathLabel;
        TargetPathInput.Kind = isFolder ? PathKind.Folder : PathKind.File;
        TargetPathInput.Title = isFolder ? Localization.DeleteSelectFolderTitle : Localization.DeleteSelectFileTitle;
        TargetPathInput.Watermark = isFolder ? Localization.DeleteFolderWatermark : Localization.DeleteFileWatermark;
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
        var raw = (TargetPathInput.Path ?? "").Trim();

        RiskNotice.IsVisible = false;
        MismatchNotice.IsVisible = false;

        // 空值是新建条目的常态：中性引导，不标红制造焦虑。
        if (string.IsNullOrEmpty(raw))
        {
            if (writeBack) Settings.TargetPath = "";
            Card.Summary = Localization.DeleteSummaryEmpty;
            Card.IsInvalid = false;
            Echo.Set(isFolder ? Localization.DeleteEchoEmptyFolderTitle : Localization.DeleteEchoEmptyFileTitle, Localization.DeleteEchoEmptyDesc);
            Note.Set(isFolder && !OperatingSystem.IsWindows()
                ? Localization.DeleteFolderNonWinWarn
                : null,
                NoteLevel.Warning);
            return;
        }

        if (HasInvalidPathCharacters(raw))
        {
            Card.Summary = Localization.DeleteSummaryInvalid;
            Card.IsInvalid = true;
            Echo.Set(Localization.DeleteInvalidCharsTitle, Localization.DeleteInvalidCharsDesc, NoteLevel.Error);
            Note.Set(Localization.DeleteInvalidCharsNote, NoteLevel.Error);
            return;
        }

        if (IsRootPath(raw))
        {
            // 与 DeleteAction.cs 根目录守卫保持一致：禁止删除磁盘或共享根目录。
            Card.Summary = Localization.DeleteSummaryRoot;
            Card.IsInvalid = true;
            Echo.Set(Localization.DeleteRootTitle, Localization.DeleteRootDesc, NoteLevel.Error);
            Note.Set(Localization.DeleteRootNote, NoteLevel.Error);
            return;
        }

        // 文件模式填了已存在的文件夹，或文件夹模式填了已存在的文件：提示并提供一键切换。
        if (!isFolder && Directory.Exists(raw))
        {
            Card.Summary = Localization.DeleteSummaryMismatch;
            Card.IsInvalid = true;
            Echo.Set(Localization.DeleteMismatchIsFolderTitle, Localization.DeleteMismatchIsFolderDesc, NoteLevel.Error);
            MismatchNotice.Text = Localization.DeleteMismatchIsFolderNotice;
            SwitchModeButton.Content = Localization.DeleteSwitchToFolder;
            MismatchNotice.IsVisible = true;
            Note.Set(null);
            return;
        }

        if (isFolder && File.Exists(raw))
        {
            Card.Summary = Localization.DeleteSummaryMismatch;
            Card.IsInvalid = true;
            Echo.Set(Localization.DeleteMismatchIsFileTitle, Localization.DeleteMismatchIsFileDesc, NoteLevel.Error);
            MismatchNotice.Text = Localization.DeleteMismatchIsFileNotice;
            SwitchModeButton.Content = Localization.DeleteSwitchToFile;
            MismatchNotice.IsVisible = true;
            Note.Set(null);
            return;
        }

        if (writeBack) Settings.TargetPath = raw;

        var trimmedDisplay = Path.TrimEndingDirectorySeparator(raw);
        var displayName = Path.GetFileName(trimmedDisplay);
        if (string.IsNullOrEmpty(displayName)) displayName = trimmedDisplay;

        Card.Summary = string.Format(isFolder ? Localization.DeleteSummaryFolderFmt : Localization.DeleteSummaryFileFmt, displayName);
        Card.IsInvalid = false;
        Echo.Set(string.Format(isFolder ? Localization.DeleteEchoFolderFmt : Localization.DeleteEchoFileFmt, displayName), raw);

        if (IsSensitiveSystemPath(trimmedDisplay))
        {
            RiskNotice.Level = NoteLevel.Warning;
            RiskNotice.Text = Localization.DeleteRiskSystemPath;
            RiskNotice.IsVisible = true;
        }
        else if (isFolder)
        {
            RiskNotice.Level = NoteLevel.Warning;
            RiskNotice.Text = Localization.DeleteRiskFolderRecursive;
            RiskNotice.IsVisible = true;
        }

        if (isFolder && !OperatingSystem.IsWindows())
        {
            Note.Set(Localization.DeleteFolderNonWinExecWarn, NoteLevel.Warning);
        }
        else if ((!isFolder && !File.Exists(raw)) || (isFolder && !Directory.Exists(raw)))
        {
            Note.Set(isFolder ? Localization.DeleteMissingFolderWarn : Localization.DeleteMissingFileWarn, NoteLevel.Warning);
        }
        else
        {
            Note.Set(Localization.DeleteConfirmSafeNote);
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
