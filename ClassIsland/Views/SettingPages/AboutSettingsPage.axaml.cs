using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using AsyncImageLoader;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using ClassIsland.Core.Extensions.UI;
using ClassIsland.Core.Extensions;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.VisualTree;
using ClassIsland.Assets.Localization.SettingsPage.About;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Abstractions.Services.Management;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Controls;
using ClassIsland.Core.Enums.SettingsWindow;
using ClassIsland.Core.Helpers.UI;
using ClassIsland.Core.Icons;
using ClassIsland.Core.Models.UI;
using ClassIsland.Helpers;
using ClassIsland.Models;
using ClassIsland.Models.AllContributors;
using ClassIsland.Services;
using ClassIsland.Shared;
using ClassIsland.ViewModels.SettingsPages;
using FluentAvalonia.UI.Controls;
using Microsoft.Extensions.Logging;
using Sentry;

namespace ClassIsland.Views.SettingPages;

/// <summary>
/// AboutSettingsPage.xaml 的交互逻辑
/// </summary>
[HidePageTitle]
[SettingsPageInfo("about", "关于 ClassFabric", "\ue9e4", "\ue9e3", SettingsPageCategory.About)]
public partial class AboutSettingsPage : SettingsPageBase
{
    public static string DisplayVersion => $"{AppBase.AppVersion} (Codename {AppBase.AppCodeName})";

    public static string VersionText => $"{AppBase.AppVersion}";

    /// <summary>头部淡出后（吸顶状态）它底部 58px 仍盖在吸顶条上，淡出后要让它不再响应点击，免得点吸顶条误触隐藏的图标和版本按钮。</summary>
    public static FuncValueConverter<double, bool> HeaderInteractiveConverter { get; } = new(x => x > 0.05);

    /// <summary>吸顶条的不透明度 = 1 - 头部卡片的不透明度。</summary>
    /// <summary>头像没加载出来时的占位首字母。</summary>
    public static FuncValueConverter<string?, string> InitialConverter { get; } = new(name =>
    {
        var text = name?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return "?";
        }
        return char.IsHighSurrogate(text[0]) && text.Length > 1 ? text[..2] : text[..1].ToUpperInvariant();
    });

    public static readonly IValueConverter InverseOpacityConverter = new FuncValueConverter<double, double>(x => 1 - x);

    public static string CodeNameText => $"Codename {AppBase.AppCodeName}";

    /// <summary>ClassFabric 自 2026 年起；跨年之后才显示年份范围，避免出现“2026-2026”。</summary>
    public static string ClassFabricCopyrightYears => DateTime.Now.Year > 2026 ? $"2026-{DateTime.Now.Year}" : "2026";
    
    public AboutSettingsViewModel ViewModel { get; } = IAppHost.GetService<AboutSettingsViewModel>();

    public AboutSettingsPage()
    {
        DataContext = this;
        InitializeComponent();
        ViewModel.License = AssetLoader.ReadAllText(new Uri("avares://ClassIsland/Assets/LICENSE.txt"));

        var dependenciesJson = AssetLoader.ReadAllText(new Uri("avares://ClassIsland/Assets/dependencies.g.json"));
        ViewModel.ThirdPartyLibs = JsonSerializer.Deserialize<ObservableCollection<NuGetLicenseInfo>>(dependenciesJson) ?? [];
        ViewModel.RefreshContributors();
        PageRoot.SizeChanged += (_, e) =>
        {
            // 高度变化（回声洞换句子、抽屉搜索）不影响断点，只在宽度变化时重算
            if (e.WidthChanged)
            {
                UpdateResponsiveLayout(e.NewSize.Width);
            }
        };
        _dedicationParagraphs = SplitDedication(Localization.Dedication);
            }

    private void UriNavigationCommands_OnClick(object sender, RoutedEventArgs e)
    {
        var url = e.Source switch
        {
            FASettingsExpanderItem s => s.CommandParameter?.ToString(),
            Button s => s.CommandParameter?.ToString(),
            _ => "classisland://app/test/"
        };
        IAppHost.TryGetService<IUriNavigationService>()?.NavigateWrapped(new Uri(url));
    }

    private void Hyperlink2_OnClick(object sender, RoutedEventArgs e)
    {
        IAppHost.TryGetService<IUriNavigationService>()?.NavigateWrapped(new Uri("https://github.com/DuguSand/class_form"));
    }

    private async void ButtonDiagnosticInfo_OnClick(object sender, RoutedEventArgs e)
    {
        var diagInfo = ViewModel.DiagnosticService.GetDiagnosticInfo();
        var dialog = new FAContentDialog()
        {
            Title = Localization.DiagnosticInfoDialogTitle,
            Content = new TextBox()
            {
                Text = diagInfo
            },
            IsSecondaryButtonEnabled = true,
            PrimaryButtonText = Localization.DialogOk,
            SecondaryButtonText = Localization.DialogCopy,
            DefaultButton = FAContentDialogButton.Primary
        };
        dialog.SecondaryButtonClick += ButtonCopyDiagnosticInfo_OnClick;
        await dialog.ShowAsyncAuto();
    }

    private async void ButtonCopyDiagnosticInfo_OnClick(FAContentDialog sender, FAContentDialogButtonClickEventArgs args)
    {
        await CopyDiagnosticInfoAsync();
    }

    private async void ButtonCopyDiagnosticInfoRow_OnClick(object? sender, RoutedEventArgs e)
    {
        await CopyDiagnosticInfoAsync();
    }

    private async Task CopyDiagnosticInfoAsync()
    {
        bool success = false;
        try
        {
            await TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(ViewModel.DiagnosticService.GetDiagnosticInfo());
            success = true;
        }
        catch (Exception ex)
        {
            App.GetService<ILogger<AboutSettingsPage>>().LogError(ex, "复制诊断信息失败。");
            ToastsHelper.ShowErrorToast(this, Localization.CopyFailedToast);
        }
        if (success)
        {
            ToastsHelper.ShowSuccessToast(this, Localization.CopySuccessToast);
        }
    }

    private async void ButtonCopyVersion_OnClick(object? sender, RoutedEventArgs e)
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard == null)
        {
            ToastsHelper.ShowErrorToast(this, Localization.CopyFailedToast);
            return;
        }
        try
        {
            await clipboard.SetTextAsync($"ClassFabric {AppBase.AppVersion} (Codename {AppBase.AppCodeName})");
            ToastsHelper.ShowSuccessToast(this, Localization.CopyVersionSuccessToast);
            // 按钮上也给出反馈：复制图标短暂变成对勾
            VersionCopyIcon.Glyph = FluentIcons.CheckmarkRegular;
            // 读屏器：播报按钮名称的变化（按钮上设了 LiveSetting=Polite）
            AutomationProperties.SetName(VersionButton, Localization.CopyVersionSuccessToast);
            await Task.Delay(1500);
            VersionCopyIcon.Glyph = FluentIcons.CopyRegular;
            AutomationProperties.SetName(VersionButton, Localization.CopyVersionTooltip);
        }
        catch (Exception ex)
        {
            App.GetService<ILogger<AboutSettingsPage>>().LogError(ex, "复制版本信息失败。");
            ToastsHelper.ShowErrorToast(this, Localization.CopyFailedToast);
        }
    }

    private async void ButtonContributors_OnClick(object sender, RoutedEventArgs e)
    {
        OpenDrawer("ContributorsDrawer");
        await RefreshContributors();
    }

    private void ButtonThirdPartyLibs_OnClick(object sender, RoutedEventArgs e)
    {
        OpenDrawer("ThirdPartyLibs");
    }

    private async Task RefreshContributors()
    {
        ViewModel.IsRefreshingContributors = true;
        try
        {
            ViewModel.SettingsService.Settings.ContributorsCache =
                await WebRequestHelper.Default.GetJson<AllContributorsRc>(new Uri(
                    "https://ghfast.top/https://raw.githubusercontent.com/ClassIsland/ClassIsland/master/.all-contributorsrc"));
            ViewModel.RefreshContributors();
        }
        catch (Exception ex)
        {
            App.GetService<ILogger<AboutSettingsPage>>().LogError(ex, "无法获取贡献者名单。");
            this.ShowToast(new ToastMessage()
            {
                Severity = FAInfoBarSeverity.Error,
                Title = Localization.ContributorsFetchFailedTitle,
                Message = ex.Message,
                AutoClose = false
            });
        }
        ViewModel.IsRefreshingContributors = false;
    }

    private async void ButtonRefreshContributors_OnClick(object sender, RoutedEventArgs e)
    {
        await RefreshContributors();
    }

    private void ButtonPrivacy_OnClick(object sender, RoutedEventArgs e)
    {
        new DocumentReaderWindow()
        {
            Source = new Uri("avares://ClassIsland/Assets/Documents/Privacy_.md"),
            Title = Localization.PrivacyWindowTitle
        }.ShowDialog((TopLevel.GetTopLevel(this) as Window)!);
    }

    private async void Sayings_OnMouseLeftButtonDown(object sender, RoutedEventArgs e)
    {
        if (ViewModel.IsSayingBusy)
        {
            // 正在打字时再点一下：直接显示完整句子，不用干等
            EchoTyping.Complete();
            return;
        }

        if (ViewModel.SayingsCollection.Count <= 0)
        {
            var sayings = await AssetLoader.ReadAllTextAsync(new Uri("avares://ClassIsland/Assets/Tellings.txt"));
            // 不依赖 Environment.NewLine：文件是 LF，在 Windows 上按 CRLF 切会整份文件变成一条
            var sayingsArray = sayings.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var collection = new ObservableCollection<string>(sayingsArray);
            var countRaw = collection.Count;
            for (var i = 0; i < countRaw; i++)
            {
                var randomIndex = ViewModel.Random.Next(0, collection.Count);
                ViewModel.SayingsCollection.Add(collection[randomIndex]);
                collection.RemoveAt(randomIndex);
            }
        }
        //Console.WriteLine(ViewModel.SayingsCollection.Count);
        if (ViewModel.SayingsCollection.Count > 0)
        {
            ViewModel.Sayings = ViewModel.SayingsCollection[0];
            ViewModel.SayingsCollection.RemoveAt(0);
        }
        SentrySdk.Metrics.EmitCounter("views.settings.about.sayings.click", 1);
    }

    private async void SettingsExpanderItemShowOssLicense_OnClick(object? sender, RoutedEventArgs e)
    {
        var license = await AssetLoader.ReadAllTextAsync(new Uri("avares://ClassIsland/Assets/LICENSE.txt"));
        await new FAContentDialog()
        {
            Title = Localization.OpenSourceLicense,
            Content = new TextBlock()
            {
                Text = license
            },
            PrimaryButtonText = Localization.DialogClose,
            DefaultButton = FAContentDialogButton.Primary
        }.ShowAsyncAuto();
    }

    private async void DebugBorder_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        ViewModel.AppIconClickCount++;
        if (ViewModel.SettingsService.Settings.IsDebugOptionsEnabled)
        {
            this.ShowToast(Localization.DebugMenuAlreadyEnabledToast);
            return;
        }
        if (ViewModel.AppIconClickCount >= 10)
        {
            if (ViewModel.ManagementService.Policy.DisableDebugMenu)
            {
                _ = CommonTaskDialogs.ShowDialog(Localization.DebugMenuDisabledTitle, Localization.DebugMenuDisabledMessage, this);
                return;
            }

#if !DEBUG
            var textBox = new TextBox();
            var textBlock = new TextBlock {
                TextWrapping = TextWrapping.Wrap,
                Text = Localization.DebugMenuWarningText + Environment.NewLine
            };
            var timesBlockClicked = 0;
            textBlock.PointerPressed += (_,_) => {
                timesBlockClicked++;
            };
            var r = await new FAContentDialog()
            {
                Title = Localization.DebugMenuDialogTitle,
                Content = new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        textBlock,
                        new TextBlock()
                        {
                            TextWrapping = TextWrapping.Wrap,
                            Text = string.Format(
                                Localization.DebugMenuConfirmPrompt,
                                Localization.DebugMenuConfirmPhrase)
                        },
                        textBox
                    }
                },
                PrimaryButtonText = Localization.DialogContinue,
                SecondaryButtonText = Localization.DialogCancel,
                DefaultButton = FAContentDialogButton.Primary
            }.ShowAsyncAuto();
            
            
            if (r != FAContentDialogResult.Primary)
            {
                return;
            }

            if (timesBlockClicked != 3 && textBox.Text != Localization.DebugMenuConfirmPhrase)
            {
                this.ShowWarningToast(Localization.DebugMenuVerificationFailedToast);
                return;
            }
#endif
            ViewModel.SettingsService.Settings.IsDebugOptionsEnabled = true;
            this.ShowSuccessToast(Localization.DebugMenuEnabledToast);
        }
    }

    private async void InputElementReunion_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        ViewModel.AppInfoClickCount++;
        if (ViewModel.AppInfoClickCount < 20 || ViewModel.ManagementService.Policy.DisableEasterEggs) 
            return;
        TopLevel.GetTopLevel(this)?.Clipboard?
            .SetTextAsync("5oS/5oiR5Lus5Zyo6YKj6bKc6Iqx6Iqs6Iqz55qE6KW/6aOO5bC95aS06YeN6YCi44CC");
        var advancedImage = new AdvancedImage((Uri?)null)
        {
            Source = "https://res.classisland.tech/banners/reunion.webp",
        };
        var contentDialog = new FAContentDialog()
        {
            Content = advancedImage,
            Title = Localization.ViewImageDialogTitle,
            PrimaryButtonText = Localization.DialogClose,
            DefaultButton = FAContentDialogButton.Primary,
            SecondaryButtonText = Localization.ViewInBrowser
        };
        var r = await contentDialog.ShowAsyncAuto();
        if (r == FAContentDialogResult.Secondary)
        {
            IAppHost.GetService<IUriNavigationService>().NavigateWrapped(new Uri("https://res.classisland.tech/banners/reunion.webp"));
        }
    }

    private const double WideTilesWidth = 760;
    private const double SingleColumnTilesWidth = 340;
    private const double CompactCreditsWidth = 520;
    private const double NarrowHeroWidth = 600;

    private int _tileColumns = -1;
    private bool? _heroNarrow;
    private bool? _creditsTwoColumns;

    /// <summary>
    /// 按内容区宽度调整排版：链接卡列数、鸣谢网格列数、头像叠放显隐、头部形态。
    /// 阈值与设计稿一致（760 / 340 / 520 / 600），Avalonia 没有容器查询，所以在这里手动切换。
    /// </summary>
    private void UpdateResponsiveLayout(double width)
    {
        var columns = width >= WideTilesWidth ? 4 : width >= SingleColumnTilesWidth ? 2 : 1;
        if (columns != _tileColumns)
        {
            _tileColumns = columns;
            TilesGrid.Columns = columns;
        }

        ContributorStack.IsVisible = width >= CompactCreditsWidth;
        UpdateCreditsLayout(width >= CompactCreditsWidth);

        UpdateHeroLayout(width < NarrowHeroWidth);
        UpdateDedicationLayout(width);
    }

    // 寄语拆成最多两段，每段再拆成“逗号前 / 逗号后”两个分句
    private readonly (string First, string? Second, string Joiner)[] _dedicationParagraphs;

    private static (string First, string? Second, string Joiner)[] SplitDedication(string text)
    {
        var sentences = Regex.Split(text.Trim(), @"(?<=[。！？.!?])\s*")
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToArray();
        if (sentences.Length > 2)
        {
            sentences = [sentences[0], string.Join("", sentences.Skip(1))];
        }
        return sentences.Select(sentence =>
        {
            var index = sentence.IndexOfAny(['，', ',']);
            if (index < 0 || index >= sentence.Length - 1)
            {
                return (sentence, (string?)null, "");
            }
            return (sentence[..(index + 1)], (string?)sentence[(index + 1)..].TrimStart(), char.IsAscii(sentence[index]) ? " " : "");
        }).ToArray();
    }

    /// <summary>
    /// 一行放得下就一行；放不下就在逗号处断成两行，而不是在分句中间断开。
    /// </summary>
    private void UpdateDedicationLayout(double width)
    {
        TextBlock[] blocks = [DedicationLine1, DedicationLine2];
        for (var i = 0; i < blocks.Length; i++)
        {
            var block = blocks[i];
            if (i >= _dedicationParagraphs.Length)
            {
                block.IsVisible = false;
                continue;
            }
            block.IsVisible = true;
            var (first, second, joiner) = _dedicationParagraphs[i];
            if (second == null)
            {
                block.TextWrapping = TextWrapping.Wrap;
                block.Text = first;
                continue;
            }
            block.TextWrapping = TextWrapping.NoWrap;
            block.Text = first + joiner + second;
            block.Measure(Size.Infinity);
            if (block.DesiredSize.Width > width)
            {
                block.Text = first + "\n" + second;
                block.TextWrapping = TextWrapping.Wrap;
            }
        }
    }

    private void UpdateCreditsLayout(bool twoColumns)
    {
        if (_creditsTwoColumns == twoColumns)
        {
            return;
        }
        _creditsTwoColumns = twoColumns;
        CreditsGrid.ColumnDefinitions = new ColumnDefinitions(twoColumns ? "*,*" : "*");
        CreditsGrid.RowDefinitions = new RowDefinitions(string.Join(",", Enumerable.Repeat("Auto", twoColumns ? 5 : 8)));
        Border[] cells = [CreditInspired, CreditTheme, CreditFont, CreditWeather, CreditServer, CreditServices, CreditSpecial, CreditTesting];
        for (var i = 0; i < cells.Length; i++)
        {
            var wide = i >= 6;
            var row = twoColumns ? (wide ? 3 + (i - 6) : i / 2) : i;
            var lastRow = twoColumns ? 4 : cells.Length - 1;
            Grid.SetRow(cells[i], row);
            Grid.SetColumn(cells[i], twoColumns && !wide ? i % 2 : 0);
            Grid.SetColumnSpan(cells[i], twoColumns && wide ? 2 : 1);
            // 分隔线画在格子自己的边框上：左列格子右侧一条，除最后一行外下方一条
            var rightDivider = twoColumns && !wide && i % 2 == 0;
            cells[i].BorderThickness = new Thickness(0, 0, rightDivider ? 1 : 0, row < lastRow ? 1 : 0);
        }
    }

    /// <summary>窄于 600 时头部缩小图标与字号，版本按钮换到第二行。</summary>
    private void UpdateHeroLayout(bool narrow)
    {
        if (_heroNarrow == narrow)
        {
            return;
        }
        _heroNarrow = narrow;
        LogoBorder.Width = LogoBorder.Height = narrow ? 56 : 72;
        LogoBorder.Margin = new Thickness(0, 0, narrow ? 14 : 20, 0);
        WordText.FontSize = narrow ? 24 : 28;
        WordText.LineHeight = narrow ? 30 : 36;
        Grid.SetRow(VersionButton, narrow ? 1 : 0);
        Grid.SetColumn(VersionButton, narrow ? 0 : 2);
        Grid.SetColumnSpan(VersionButton, narrow ? 3 : 1);
        VersionButton.Margin = narrow ? new Thickness(0, 16, 0, 0) : new Thickness(16, 0, 0, 0);
    }
}
