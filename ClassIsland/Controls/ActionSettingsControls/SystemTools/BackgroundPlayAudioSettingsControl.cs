using Avalonia;
using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ClassIsland.Assets.Localization.Controls.AutomationActions;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Models.Actions.SystemTools;
using ClassIsland.Shared;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Controls.ActionSettingsControls.SystemTools;

public class BackgroundPlayAudioSettingsControl : ActionSettingsControlBase<BackgroundPlayAudioSettings>
{
    private readonly CheckBox _notifyCheckBox;
    private readonly TextBox _audioPathBox;
    private readonly CheckBox _waitForCompletedCheckBox;

    public BackgroundPlayAudioSettingsControl()
    {
        var panel = new StackPanel { Spacing = 10, Margin = new(10) };

        panel.Children.Add(new TextBlock
        {
            Text = Localization.AudioTitle,
            FontWeight = FontWeight.Bold,
            FontSize = 14
        });

        var pathPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };

        _audioPathBox = new TextBox
        {
            PlaceholderText = Localization.AudioPathPlaceholder,
            Width = 320,
            IsReadOnly = true
        };
        pathPanel.Children.Add(_audioPathBox);

        var browseButton = new Button
        {
            Content = Localization.BrowseEllipsis,
            Width = 80
        };
        browseButton.Click += async (_, _) => await BrowseAudioFileAsync();
        pathPanel.Children.Add(browseButton);

        panel.Children.Add(pathPanel);

        panel.Children.Add(new TextBlock
        {
            Text = Localization.AudioAsciiHint,
            Foreground = Brushes.OrangeRed,
            FontSize = 12
        });

        _notifyCheckBox = new CheckBox { Content = Localization.NotifyOnExecute };

        _waitForCompletedCheckBox = new CheckBox
        {
            Content = Localization.AudioWaitCompleted,
            IsChecked = false
        };
        _waitForCompletedCheckBox.IsCheckedChanged += (_, _) =>
        {
            Settings.WaitForPlaybackCompleted = _waitForCompletedCheckBox.IsChecked == true;
            // 通知要等播放结束才发，不等待播放完成时这个开关没有意义，直接禁用。
            _notifyCheckBox.IsEnabled = _waitForCompletedCheckBox.IsChecked != true;
            if (!_notifyCheckBox.IsEnabled)
                _notifyCheckBox.IsChecked = false;
        };
        panel.Children.Add(_waitForCompletedCheckBox);

        _notifyCheckBox.IsCheckedChanged += (_, _) => { Settings.NotifyOnExecute = _notifyCheckBox.IsChecked ?? false; };
        panel.Children.Add(_notifyCheckBox);

        Content = panel;
    }

    // 基类没有插件宿主里的 OnInitialized 钩子，改在挂到可视树时读取设置（此时 Settings 已就绪）。
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _notifyCheckBox.IsChecked = Settings.NotifyOnExecute;
        _notifyCheckBox.IsEnabled = !Settings.WaitForPlaybackCompleted;
        if (Settings.WaitForPlaybackCompleted)
            _notifyCheckBox.IsChecked = false;
        _audioPathBox.Text = Settings.AudioFilePath;
        _waitForCompletedCheckBox.IsChecked = Settings.WaitForPlaybackCompleted;
    }

    private async Task BrowseAudioFileAsync()
    {
        try
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null)
            {
                var logger = IAppHost.TryGetService<ILogger<BackgroundPlayAudioSettingsControl>>();
                logger?.LogWarning("无法获取 TopLevel");
                return;
            }

            var options = new FilePickerOpenOptions
            {
                Title = Localization.AudioPickerTitle,
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType(Localization.AudioFileType) { Patterns = ["*.mp3", "*.wav", "*.flac", "*.ogg", "*.m4a", "*.aac"] },
                    new FilePickerFileType(Localization.AllFilesFilter) { Patterns = ["*"] }
                ]
            };

            var result = await topLevel.StorageProvider.OpenFilePickerAsync(options);
            if (result is { Count: > 0 })
            {
                var normalizedPath = NormalizePathForWindows(result[0].Path.LocalPath);
                if (ContainsChinese(normalizedPath))
                {
                    var logger = IAppHost.TryGetService<ILogger<BackgroundPlayAudioSettingsControl>>();
                    logger?.LogWarning("后台播放音频不支持中文路径或中文文件名：{Path}", normalizedPath);
                    _audioPathBox.Text = Localization.AudioAsciiError;
                    return;
                }

                Settings.AudioFilePath = normalizedPath;
                _audioPathBox.Text = normalizedPath;
            }
        }
        catch (Exception ex)
        {
            var logger = IAppHost.TryGetService<ILogger<BackgroundPlayAudioSettingsControl>>();
            logger?.LogError(ex, "选择音频文件失败");
        }
    }

    private static string NormalizePathForWindows(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return path;
        }

        var normalized = Uri.UnescapeDataString(path);
        if (OperatingSystem.IsWindows() && normalized.StartsWith("/") &&
            normalized.Length > 2 && char.IsLetter(normalized[1]) && normalized[2] == ':')
        {
            normalized = normalized[1..];
        }

        return normalized;
    }

    private static bool ContainsChinese(string text)
    {
        foreach (var c in text)
        {
            if (c is >= '\u4E00' and <= '\u9FFF')
            {
                return true;
            }
        }

        return false;
    }
}
