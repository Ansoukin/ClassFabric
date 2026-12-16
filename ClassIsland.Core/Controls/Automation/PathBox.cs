using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ClassIsland.Core.Assets.Localization.Controls;
using ClassIsland.Platforms.Abstraction;

namespace ClassIsland.Core.Controls.Automation;

/// <summary>
/// <see cref="PathBox"/> 选取的路径类型。
/// </summary>
public enum PathKind
{
    /// <summary>选择一个已有的文件。</summary>
    File,
    /// <summary>选择一个文件夹。</summary>
    Folder,
    /// <summary>选择保存文件的位置。</summary>
    SaveFile
}

/// <summary>
/// 路径输入框：左侧是可以直接输入的文本框，右侧是“浏览”按钮。
/// 选取对话框通过 <see cref="PlatformServices.FilePickerService"/> 打开，
/// 因此在需要书签的平台上行为与应用其他位置一致。
/// 路径是否存在、是否可写由编辑器自行校验。
/// </summary>
public class PathBox : UserControl
{
    /// <summary>
    /// 当前路径，默认双向绑定。
    /// </summary>
    public static readonly StyledProperty<string?> PathProperty =
        AvaloniaProperty.Register<PathBox, string?>(nameof(Path), defaultBindingMode: BindingMode.TwoWay);

    /// <summary>
    /// 选取的类型，默认为文件。
    /// </summary>
    public static readonly StyledProperty<PathKind> KindProperty =
        AvaloniaProperty.Register<PathBox, PathKind>(nameof(Kind), PathKind.File);

    /// <summary>
    /// 选取对话框的标题。
    /// </summary>
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<PathBox, string?>(nameof(Title));

    /// <summary>
    /// 文本框为空时显示的提示文字。
    /// </summary>
    public static readonly StyledProperty<string?> WatermarkProperty =
        AvaloniaProperty.Register<PathBox, string?>(nameof(Watermark));

    /// <summary>
    /// 浏览按钮上的文字。
    /// </summary>
    public static readonly StyledProperty<string> BrowseTextProperty =
        AvaloniaProperty.Register<PathBox, string>(nameof(BrowseText), string.Empty);

    private readonly TextBox _box = new();
    private readonly Button _browse = new();

    /// <summary>
    /// 创建路径输入框。
    /// </summary>
    public PathBox()
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto")
        };
        _browse.Margin = new Thickness(8, 0, 0, 0);
        Grid.SetColumn(_box, 0);
        Grid.SetColumn(_browse, 1);
        grid.Children.Add(_box);
        grid.Children.Add(_browse);
        Content = grid;

        SetCurrentValue(BrowseTextProperty, Localization.CommonBrowseEllipsis);
        _browse.Content = BrowseText;
        AutomationProperties.SetName(_browse, BrowseText);
        _box.TextChanged += (_, _) => SetCurrentValue(PathProperty, _box.Text ?? "");
        _browse.Click += OnBrowseClick;
    }

    /// <summary>
    /// 当前路径。
    /// </summary>
    public string? Path
    {
        get => GetValue(PathProperty);
        set => SetValue(PathProperty, value);
    }

    /// <summary>
    /// 选取的类型。
    /// </summary>
    public PathKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    /// <summary>
    /// 选取对话框的标题。
    /// </summary>
    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>
    /// 文本框为空时显示的提示文字。
    /// </summary>
    public string? Watermark
    {
        get => GetValue(WatermarkProperty);
        set => SetValue(WatermarkProperty, value);
    }

    /// <summary>
    /// 浏览按钮上的文字。
    /// </summary>
    public string BrowseText
    {
        get => GetValue(BrowseTextProperty);
        set => SetValue(BrowseTextProperty, value);
    }

    /// <summary>
    /// 文件类型过滤，仅在 <see cref="Kind"/> 为 <see cref="PathKind.File"/> 时使用。
    /// </summary>
    public IReadOnlyList<FilePickerFileType>? FileTypes { get; set; }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PathProperty)
        {
            var text = change.GetNewValue<string?>() ?? "";
            if (_box.Text != text)
            {
                _box.Text = text;
            }
        }
        else if (change.Property == WatermarkProperty)
        {
            _box.PlaceholderText = change.GetNewValue<string?>();
        }
        else if (change.Property == BrowseTextProperty)
        {
            var text = change.GetNewValue<string>();
            _browse.Content = text;
            AutomationProperties.SetName(_browse, text);
        }
    }

    private async void OnBrowseClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null)
            {
                return;
            }

            var service = PlatformServices.FilePickerService;
            string? result;
            switch (Kind)
            {
                case PathKind.Folder:
                    result = (await service.OpenFoldersPickerAsync(
                        new FolderPickerOpenOptions { Title = Title, AllowMultiple = false }, topLevel))
                        .FirstOrDefault();
                    break;
                case PathKind.SaveFile:
                    result = await service.SaveFilePickerAsync(
                        new FilePickerSaveOptions { Title = Title }, topLevel);
                    break;
                default:
                    result = (await service.OpenFilesPickerAsync(
                        new FilePickerOpenOptions { Title = Title, AllowMultiple = false, FileTypeFilter = FileTypes },
                        topLevel)).FirstOrDefault();
                    break;
            }

            if (!string.IsNullOrEmpty(result))
            {
                SetCurrentValue(PathProperty, result);
            }
        }
        catch (Exception ex)
        {
            // 事件处理函数中的异常不会被基建捕获，这里记录后忽略，避免选取对话框出错时应用崩溃。
            Trace.TraceError("路径选取失败：" + ex);
        }
    }
}
