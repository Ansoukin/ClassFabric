using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Labs.Input;
using Avalonia.Platform;
using ClassIsland.Assets.Localization.Windows.Welcome;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Extensions;
using ClassIsland.Core.Extensions.UI;
using ClassIsland.Core.Helpers.UI;
using ClassIsland.Core.Models.UI;
using ClassIsland.Helpers;
using ClassIsland.Shared;
using ClassIsland.ViewModels;
using ClassIsland.Views.WelcomePages;
using FluentAvalonia.UI.Controls;
using FluentAvalonia.UI.Media.Animation;
using Microsoft.Extensions.Logging;
using WindowsShortcutFactory;

namespace ClassIsland.Views;

public partial class WelcomeWindow : ViewBase, IFANavigationPageFactory
{
    public static readonly ICommand WelcomeNavigateBackCommand = new RoutedCommand(nameof(WelcomeNavigateBackCommand));

    public static readonly ICommand WelcomeNavigateForwardCommand = new RoutedCommand(nameof(WelcomeNavigateForwardCommand));

    public static readonly ICommand FinishWelcomeWizardCommand = new RoutedCommand(nameof(FinishWelcomeWizardCommand));

    public WelcomeViewModel ViewModel { get; } = IAppHost.GetService<WelcomeViewModel>();

    public List<Type> Pages { get; set; } = [];

    public bool IsOnboarding { get; set; } = false;

    public bool IsRefreshing { get; set; } = false;

    private bool _isRefreshCompleted;
    private Action? _sheetAcceptAction;

    private Dictionary<(Type PageType, string LanguageCode), object?> PageCache { get; } = new();

    public WelcomeWindow()
    {
        InitializeComponent();
        FaFrameLifetimeHelper.Attach(MainFrame);
        DataContext = this;
        SetWelcomeExperience(false, true, false);
    }

    public void SetWelcomeExperience(bool isRefreshing, bool isOnboarding, bool isRefreshCompleted)
    {
        _isRefreshCompleted = isRefreshCompleted;
        Pages = BuildStandardPages(isRefreshing, isOnboarding, isRefreshCompleted);

        ViewModel.IsOnboarding = IsOnboarding = isOnboarding;
        IsRefreshing = isRefreshing;
        ViewModel.UpdateStepProgress(0, Pages.Count, Pages);
    }

    private static List<Type> BuildStandardPages(bool isRefreshing, bool isOnboarding, bool isRefreshCompleted)
    {
        List<Type> pages =
        [
            typeof(LanguagePage),
            typeof(WelcomePage),
            typeof(LicensePage),
            typeof(RefreshingPage),
            typeof(GeneralPage),
            typeof(ColorThemePage),
            typeof(AppearancePage),
            typeof(SystemPage),
            typeof(FinishPage)
        ];
        if (isRefreshCompleted || !isRefreshing)
        {
            pages.Remove(typeof(RefreshingPage));
        }
        if (isRefreshCompleted || !isOnboarding)
        {
            pages.Remove(typeof(LanguagePage));
            pages.Remove(typeof(WelcomePage));
            pages.Remove(typeof(LicensePage));
        }
        if (!isOnboarding)
        {
            pages.Remove(typeof(SystemPage));
        }

        return pages;
    }

    public void RestoreStandardPages()
    {
        Pages = BuildStandardPages(IsRefreshing, IsOnboarding, _isRefreshCompleted);
        RefreshStepProgress();
    }

    public void NavigateToBranch(params Type[] branchPages)
    {
        CloseDocumentSheet();
        Pages.Clear();
        Pages.AddRange(branchPages);
        var current = ViewModel.CurrentPage;
        var currentIndex = current != null ? Pages.IndexOf(current) : -1;
        var nextIndex = currentIndex >= 0 ? Math.Min(currentIndex + 1, Pages.Count - 1) : 0;
        var target = Pages[nextIndex];
        ViewModel.CurrentPage = target;
        ViewModel.UpdateStepProgress(nextIndex, Pages.Count, Pages);
        MainFrame.Navigate(target, null, new FASlideNavigationTransitionInfo
        {
            Effect = FASlideNavigationTransitionEffect.FromRight,
            FromHorizontalOffset = 44
        });
    }

    public void ClearCachedPagesExcept(Type keepType)
    {
        var keysToRemove = new List<(Type PageType, string LanguageCode)>();
        foreach (var key in PageCache.Keys)
        {
            if (key.PageType != keepType)
            {
                keysToRemove.Add(key);
            }
        }

        foreach (var key in keysToRemove)
        {
            PageCache.Remove(key);
        }

        MainFrame.BackStack.Clear();
        MainFrame.ForwardStack.Clear();
        ViewModel.RefreshChapterLabels();
        SheetCloseButton.Content = Localization.OssLicenseDialogClose;
        SheetAcceptButton.Content = Localization.SheetAcceptAction;
    }

    public void RefreshStepProgress()
    {
        var current = ViewModel.CurrentPage ?? (Pages.Count > 0 ? Pages[0] : null);
        var index = current != null ? Math.Max(0, Pages.IndexOf(current)) : 0;
        ViewModel.UpdateStepProgress(index, Pages.Count, Pages);
    }

    public async Task OpenDocumentSheetAsync(string title, Uri assetUri, bool isMarkdown, Action? onAccept = null)
    {
        SheetTitleText.Text = title;
        SheetCloseButton.Content = Localization.OssLicenseDialogClose;
        SheetAcceptButton.Content = Localization.SheetAcceptAction;
        _sheetAcceptAction = onAccept;
        SheetAcceptButton.IsVisible = onAccept != null;

        var content = await AssetLoader.ReadAllTextAsync(assetUri);
        if (isMarkdown)
        {
            SheetPlainTextContainer.IsVisible = false;
            SheetMarkdownViewer.Markdown = content;
            SheetMarkdownViewer.IsVisible = true;
        }
        else
        {
            SheetMarkdownViewer.IsVisible = false;
            SheetPlainTextBlock.Text = content;
            SheetPlainTextScroll.Offset = Vector.Zero;
            SheetPlainTextContainer.IsVisible = true;
        }

        DocumentSheet.Classes.Add("open");
    }

    private void TitleBarDragStrip_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Handled || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (TopLevel.GetTopLevel(this) is not Window window)
        {
            return;
        }

        if (e.ClickCount == 2 && CanResize && CanMaximize)
        {
            window.WindowState = window.WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
            e.Handled = true;
            return;
        }

        window.BeginMoveDrag(e);
        e.Handled = true;
    }

    public void CloseDocumentSheet()
    {
        DocumentSheet.Classes.Remove("open");
        _sheetAcceptAction = null;
    }

    private void ButtonCloseSheet_OnClick(object? sender, RoutedEventArgs e)
    {
        CloseDocumentSheet();
    }

    private void ButtonAcceptSheet_OnClick(object? sender, RoutedEventArgs e)
    {
        var action = _sheetAcceptAction;
        CloseDocumentSheet();
        action?.Invoke();
    }

    public Control? GetPage(Type srcType)
    {
        var lang = ViewModel.SettingsService.Settings.LanguageCode ?? Services.LanguageService.DefaultLanguageCode;
        var cacheKey = (srcType, lang);
        if (PageCache.TryGetValue(cacheKey, out var v) && v is Control control)
        {
            return control;
        }
        var page = Activator.CreateInstance(srcType);
        if (page is IWelcomePage welcomePage)
        {
            welcomePage.ViewModel = ViewModel;
        }

        ViewModel.CurrentPage = srcType;
        PageCache[cacheKey] = page;
        return page as Control;
    }

    public Control? GetPageFromObject(object target)
    {
        return null;
    }

    private void Control_OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (AppBase.Current.PackagingType == "deb")
        {
            ViewModel.CreateStartupShortcut = false;
        }

        if (Pages.Count > 0)
        {
            ViewModel.CurrentPage = Pages[0];
            ViewModel.UpdateStepProgress(0, Pages.Count, Pages);
            MainFrame.Navigate(Pages[0], null, new FAEntranceNavigationTransitionInfo { FromVerticalOffset = 16 });
        }
    }

    private void CommandBindingNavigateForward_OnExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        CloseDocumentSheet();
        var current = ViewModel.CurrentPage ?? Pages[0];
        var index = Math.Min(Pages.IndexOf(current) + 1, Pages.Count - 1);
        var type = Pages[index];
        ViewModel.CurrentPage = type;
        ViewModel.UpdateStepProgress(index, Pages.Count, Pages);
        FANavigationTransitionInfo transition = type == typeof(FinishPage)
            ? new FASuppressNavigationTransitionInfo()
            : new FASlideNavigationTransitionInfo
            {
                Effect = FASlideNavigationTransitionEffect.FromRight,
                FromHorizontalOffset = 44
            };
        MainFrame.Navigate(type, null, transition);
    }

    private void CommandBindingNavigateBack_OnExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        CloseDocumentSheet();
        var current = ViewModel.CurrentPage ?? Pages[0];
        var index = Math.Max(Pages.IndexOf(current) - 1, 0);
        var type = Pages[index];
        ViewModel.CurrentPage = type;

        if (type == typeof(WelcomePage) && (Pages.Contains(typeof(JoinManagementPage)) || Pages.Contains(typeof(DataTransferPage)) || Pages.Contains(typeof(OobeDataTransferPage))))
        {
            Pages = BuildStandardPages(IsRefreshing, IsOnboarding, _isRefreshCompleted);
            index = Math.Max(0, Pages.IndexOf(typeof(WelcomePage)));
        }

        ViewModel.UpdateStepProgress(index, Pages.Count, Pages);
        MainFrame.Navigate(type, null, new FASlideNavigationTransitionInfo
        {
            Effect = FASlideNavigationTransitionEffect.FromLeft,
            FromHorizontalOffset = 44
        });
    }

    [SupportedOSPlatform("windows")]
    private async Task CreateShortcutsWindows()
    {
        var startupPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "ClassIsland.lnk");
        var startMenuPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "ClassIsland.lnk");
        var desktopPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ClassIsland.lnk");
        using var shortcut = new WindowsShortcut();
        shortcut.Path = AppBase.ExecutingEntrance;
        shortcut.WorkingDirectory = Path.GetDirectoryName(AppBase.ExecutingEntrance);
        if (ViewModel.CreateStartupShortcut)
            shortcut.Save(startupPath);
        if (ViewModel.CreateStartMenuShortcut)
            shortcut.Save(startMenuPath);
        if (ViewModel.CreateDesktopShortcut)
            shortcut.Save(desktopPath);
        if (ViewModel.RegisterUrlScheme)
            UriProtocolRegisterHelper.Register();
        if (ViewModel is { CreateClassSwapShortcut: true, RegisterUrlScheme: true })
            await ShortcutHelpers.CreateClassSwapShortcutAsync();
    }

    private async Task CreateShortcutsFreedesktop()
    {
        var startupPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".config/autostart/cn.classfabric.app.desktop");
        var startMenuPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".local/share/applications/cn.classfabric.app.desktop");
        var desktopPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ClassIsland.desktop");

        if (ViewModel.CreateStartupShortcut)
            await ShortcutHelpers.CreateFreedesktopShortcutAsync(startupPath);
        if (ViewModel.CreateStartMenuShortcut)
            await ShortcutHelpers.CreateFreedesktopShortcutAsync(startMenuPath);
        if (ViewModel.CreateDesktopShortcut)
            await ShortcutHelpers.CreateFreedesktopShortcutAsync(desktopPath);

        if (ViewModel.CreateStartupShortcut || ViewModel.CreateStartMenuShortcut || ViewModel.CreateDesktopShortcut)
        {
            await ShortcutHelpers.CopyFreeDesktopIconAsync();
        }
    }

    private async void CommandBindingFinishWizard_OnExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        CloseDocumentSheet();
        if (e.Parameter is string uri && !string.IsNullOrWhiteSpace(uri))
        {
            ViewModel.PostFinishUri = uri;
        }

        ViewModel.CanClose = true;
        ViewModel.IsWizardCompleted = true;
        if (IsOnboarding)
        {
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    await CreateShortcutsWindows();
                }

                if (OperatingSystem.IsLinux())
                {
                    await CreateShortcutsFreedesktop();
                }
            }
            catch (Exception ex)
            {
                App.GetService<ILogger<WelcomeWindow>>().LogError(ex, "无法创建快捷方式。");
            }
            ViewModel.TutorialService.ResetTutorialCompletedState();
            ViewModel.SettingsService.Settings.RefreshingToastIsOnboardingGuide = false;
        }

        if (IsRefreshing)
        {
            ViewModel.SettingsService.Settings.LeftRefreshingToastCounts = 0;
        }

        Hide();
    }

    private async void Window_OnClosing(object? sender, ViewClosingEventArgs e)
    {
        if (ViewModel.CanClose || !IsOnboarding)
        {
            return;
        }

        e.Cancel = true;
        var r = await new FAContentDialog()
        {
            Title = Localization.ExitConfirmTitle,
            Content = Localization.ExitConfirmContent,
            PrimaryButtonText = Localization.ExitConfirmPrimary,
            SecondaryButtonText = Localization.CommonCancel,
            DefaultButton = FAContentDialogButton.Primary
        }.ShowAsyncAuto(TopLevel.GetTopLevel(this));
        if (r != FAContentDialogResult.Primary)
        {
            return;
        }

        ViewModel.CanClose = true;
        Hide();
    }
}
