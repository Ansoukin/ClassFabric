using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ClassIsland.Assets.Localization.Controls.AutomationActions;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Controls.Automation;
using ClassIsland.Core.Icons;
using ClassIsland.Models.Actions.SystemTools;

namespace ClassIsland.Controls.ActionSettingsControls.SystemTools;

/// <summary>
/// 切换壁纸行动的第四代卡片设置界面。
/// 支持图片壁纸与纯色壁纸双模式切换；设置字段 <c>Mode</c>、<c>ImagePath</c>、<c>FitStyle</c>、
/// <c>SolidColor</c>、<c>NotifyOnExecute</c> 保持不变。
/// </summary>
public partial class WallpaperSettingsControl : ActionEditorBase<WallpaperSettings>
{
    private sealed record FitOption(string Label, int FitStyle);

    // 顺序对应 FitStyle 0-5，与平台服务 SetWallpaperImage 的取值约定一致。
    private static readonly FitOption[] FitOptions =
    [
        new(Localization.WallpaperFitTile, 0),
        new(Localization.WallpaperFitCenter, 1),
        new(Localization.WallpaperFitStretch, 2),
        new(Localization.WallpaperFitFill, 3),
        new(Localization.WallpaperFitFit, 4),
        new(Localization.WallpaperFitSpan, 5)
    ];

    private static readonly FilePickerFileType[] ImageFileTypes =
    [
        new(Localization.ImageFilesFilter)
        {
            Patterns = ["*.jpg", "*.jpeg", "*.png", "*.bmp", "*.gif", "*.tiff", "*.webp"]
        },
        new(Localization.AllFilesFilter)
        {
            Patterns = ["*"]
        }
    ];

    private bool _loading;

    public WallpaperSettingsControl()
    {
        InitializeComponent();
        ImagePathInput.FileTypes = ImageFileTypes;
        FitChips.ItemsSource = FitOptions;

        ModeTabs.SelectionChanged += (_, _) => OnModeChanged();
        ImagePathInput.PropertyChanged += (_, e) =>
        {
            if (e.Property == PathBox.PathProperty) OnImageEdited();
        };
        FitChips.SelectionChanged += (_, _) => OnFitChanged();
        SolidColorPicker.ColorChanged += (_, e) => OnPickerColorChanged(e.NewColor);
        ColorHexInput.TextChanged += (_, _) => OnColorTextEdited();
        NotifyCheck.IsCheckedChanged += (_, _) => OnNotifyChanged();
    }

    protected override void OnSettingsAttached()
    {
        Card.Glyph = FluentIcons.ImageRegular;
        _loading = true;
        try
        {
            ModeTabs.SelectedIndex = Settings.Mode == ChangeWallpaperMode.SolidColor ? 1 : 0;
            ImagePathInput.Path = Settings.ImagePath;
            FitChips.SelectedItem = FitOptions.FirstOrDefault(x => x.FitStyle == Settings.FitStyle) ?? FitOptions[3];
            ColorHexInput.Text = Settings.SolidColor;
            if (TryParseColor(Settings.SolidColor, out var parsed))
            {
                SolidColorPicker.Color = parsed;
            }
            else
            {
                SolidColorPicker.Color = new Color(255, 0, 0, 0);
            }

            NotifyCheck.IsChecked = Settings.NotifyOnExecute;
        }
        finally
        {
            _loading = false;
        }

        RefreshView(writeBack: false);
    }

    private void OnModeChanged()
    {
        if (_loading) return;
        Settings.Mode = ModeTabs.SelectedIndex == 1 ? ChangeWallpaperMode.SolidColor : ChangeWallpaperMode.Image;
        RefreshView(writeBack: false);
    }

    private void OnImageEdited()
    {
        if (_loading) return;
        RefreshView(writeBack: true);
    }

    private void OnFitChanged()
    {
        if (_loading) return;
        if (FitChips.SelectedItem is FitOption opt)
        {
            Settings.FitStyle = opt.FitStyle;
        }

        RefreshView(writeBack: false);
    }

    private void OnPickerColorChanged(Color newColor)
    {
        if (_loading) return;
        var hex = FormatHex(newColor);
        _loading = true;
        ColorHexInput.Text = hex;
        _loading = false;
        Settings.SolidColor = hex;
        RefreshView(writeBack: false);
    }

    private void OnColorTextEdited()
    {
        if (_loading) return;
        RefreshView(writeBack: true);
    }

    private void OnNotifyChanged()
    {
        if (_loading) return;
        Settings.NotifyOnExecute = NotifyCheck.IsChecked ?? false;
        RefreshView(writeBack: false);
    }

    private void RefreshView(bool writeBack)
    {
        var isSolid = ModeTabs.SelectedIndex == 1;
        ImagePanel.IsVisible = !isSolid;
        SolidColorPanel.IsVisible = isSolid;

        if (!isSolid)
        {
            RefreshImageMode(writeBack);
        }
        else
        {
            RefreshSolidColorMode(writeBack);
        }
    }

    private void RefreshImageMode(bool writeBack)
    {
        var rawPath = (ImagePathInput.Path ?? "").Trim();
        var fitLabel = (FitChips.SelectedItem as FitOption)?.Label
                       ?? FitOptions.FirstOrDefault(x => x.FitStyle == Settings.FitStyle)?.Label
                       ?? Localization.WallpaperFitFill;

        if (string.IsNullOrEmpty(rawPath))
        {
            if (writeBack) Settings.ImagePath = "";
            Card.Summary = Localization.WallpaperEmptySummary;
            Card.IsInvalid = false;
            Echo.Set(Localization.WallpaperEmptyEchoTitle, Localization.WallpaperEmptyEchoDesc);
            Note.Set(OperatingSystem.IsWindows()
                ? null
                : Localization.WallpaperWinOnlyWarn,
                OperatingSystem.IsWindows() ? NoteLevel.Info : NoteLevel.Warning);
            return;
        }

        if (Directory.Exists(rawPath))
        {
            // 输入了文件夹而不是图片文件：无效不写回。
            Card.Summary = Localization.WallpaperInvalidPathSummary;
            Card.IsInvalid = true;
            Echo.Set(Localization.WallpaperFolderErrTitle, Localization.WallpaperFolderErrDesc, NoteLevel.Error);
            Note.Set(Localization.WallpaperBrowseHint, NoteLevel.Error);
            return;
        }

        if (writeBack) Settings.ImagePath = rawPath;

        var fileName = Path.GetFileName(rawPath);
        if (string.IsNullOrEmpty(fileName)) fileName = rawPath;

        Card.Summary = string.Format(Localization.WallpaperImageSummaryFmt, fileName, fitLabel);
        Card.IsInvalid = false;
        Echo.Set(string.Format(Localization.WallpaperImageEchoFmt, fitLabel), rawPath);

        if (!OperatingSystem.IsWindows())
        {
            Note.Set(Localization.WallpaperWinOnlyWarn, NoteLevel.Warning);
        }
        else if (!File.Exists(rawPath))
        {
            Note.Set(Localization.WallpaperMissingFileWarn, NoteLevel.Warning);
        }
        else
        {
            Note.Set(null);
        }
    }

    private void RefreshSolidColorMode(bool writeBack)
    {
        var raw = (ColorHexInput.Text ?? "").Trim();
        if (!TryParseColor(raw, out var color))
        {
            // 无效颜色不写回 Settings.SolidColor，保留上一次有效值。
            Card.Summary = Localization.WallpaperColorInvalidSummary;
            Card.IsInvalid = true;
            Echo.Set(Localization.WallpaperColorInvalidTitle, Localization.WallpaperColorInvalidDesc, NoteLevel.Error);
            Note.Set(Localization.WallpaperColorInvalidNote, NoteLevel.Error);
            return;
        }

        var normalizedHex = FormatHex(color);
        if (writeBack)
        {
            Settings.SolidColor = raw;
            if (SolidColorPicker.Color != color)
            {
                _loading = true;
                SolidColorPicker.Color = color;
                _loading = false;
            }
        }

        Card.Summary = string.Format(Localization.WallpaperSolidSummaryFmt, normalizedHex);
        Card.IsInvalid = false;
        Echo.Set(string.Format(Localization.WallpaperSolidEchoFmt, normalizedHex), $"RGB({color.R}, {color.G}, {color.B})");

        if (!OperatingSystem.IsWindows())
        {
            Note.Set(Localization.WallpaperWinOnlyWarn, NoteLevel.Warning);
        }
        else
        {
            Note.Set(null);
        }
    }

    private static string FormatHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    // 与 ChangeWallpaperAction.ParseColor 同口径，兼容 #RRGGBB 与 R,G,B 两种历史写法。
    private static bool TryParseColor(string? value, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(value)) return false;

        var trimmed = value.Trim();
        var hex = trimmed.StartsWith('#') ? trimmed[1..] : trimmed;
        if (hex.Length == 6 && int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            color = new Color(255, (byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF));
            return true;
        }

        var parts = trimmed.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 3 &&
            byte.TryParse(parts[0], out var r) &&
            byte.TryParse(parts[1], out var g) &&
            byte.TryParse(parts[2], out var b))
        {
            color = new Color(255, r, g, b);
            return true;
        }

        return false;
    }
}
