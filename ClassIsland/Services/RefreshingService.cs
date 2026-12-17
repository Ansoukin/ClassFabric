using System;
using System.Threading.Tasks;
using ClassIsland.Assets.Localization.Services.App;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Platforms.Abstraction.Models;
using ClassIsland.Shared;
using ClassIsland.Shared.Helpers;
using ClassIsland.Views;
using FluentAvalonia.UI.Controls;

namespace ClassIsland.Services;

public class RefreshingService(SettingsService settingsService, IExactTimeService exactTimeService) : IRefreshingService
{
    public static string DefaultOnboardingToastTitle => Localization.RefreshingOnboardingTitle;

    public static string DefaultOnboardingToastBody => Localization.RefreshingOnboardingBody;

    public static string DefaultRefreshingToastTitle => Localization.RefreshingToastTitle;

    public static string DefaultRefreshingToastBody => Localization.RefreshingToastBody;
    
    public SettingsService SettingsService { get; } = settingsService;
    public IExactTimeService ExactTimeService { get; } = exactTimeService;

    public async Task<bool> Initialize()
    {
        var now = ExactTimeService.GetCurrentLocalDateTime();
        var lastStartup = SettingsService.Settings.AppLastStartedTime;
        SettingsService.Settings.AppLastStartedTime = now;

        if ((now.Date - lastStartup.Date).TotalDays >= SettingsService.Settings.RefreshingToastThresholdDays || SettingsService.Settings.ShowRefreshingToastOnNextStart)
        {
            SettingsService.Settings.ShowRefreshingToastOnNextStart = false;
            SettingsService.Settings.LeftRefreshingToastCounts = SettingsService.Settings.MaxRefreshingToastCounts;
        }

        if (!SettingsService.Settings.IsRefreshingToastEnabled || SettingsService.Settings.LeftRefreshingToastCounts <= 0)
        {
            SettingsService.Settings.LeftRefreshingToastCounts = 0;
            return false;
        }

        SettingsService.Settings.LeftRefreshingToastCounts--;
        if (SettingsService.Settings.RefreshingToastIsOnboardingGuide)
        {
            if (SettingsService.Settings.LeftRefreshingToastCounts <= 0)
            {
                SettingsService.Settings.RefreshingToastIsOnboardingGuide = false;
            }
            return await ShowOnboardingDialog();
        }

        await ShowRefreshingToast();

        return false;
    }

    private async Task ShowRefreshingToast()
    {
        await PlatformServices.DesktopToastService.ShowToastAsync(new DesktopToastContent()
        {
            Title = DefaultRefreshingToastTitle,
            Body = DefaultRefreshingToastBody,
            Buttons =
            {
                [Localization.RefreshingToastLaterBtn] = () => { },
                [Localization.RefreshingToastNowBtn] = async void () => await BeginRefresh(),
            }
        });
    }

    public async Task<bool> ShowOnboardingDialog(bool isTest=false)
    {
        var r = await new FATaskDialog()
        {
            Header = SettingsService.Settings.OnboardingToastTitle,
            Content = SettingsService.Settings.OnboardingToastBody,
            Buttons =
            [
                new FATaskDialogButton(Localization.RefreshingOnboardingExitBtn, 0),
                new FATaskDialogButton(Localization.RefreshingOnboardingLaterBtn, 1),
                new FATaskDialogButton(Localization.RefreshingOnboardingOkBtn,2)
                {
                    IsDefault = true
                },
            ],
            XamlRoot = AppBase.Current.GetRootWindow(),
            Title = Localization.RefreshingOnboardingDialogTitle
        }.ShowAsync();
        if (Equals(r, 0))
        {
            PlatformServices.DesktopService.IsAutoStartEnabled = false;
            SettingsService.Settings.LeftRefreshingToastCounts = 0;
            SettingsService.Settings.RefreshingToastIsOnboardingGuide = false;
            AppBase.Current.Stop();
            return true;
        }
        if (!Equals(r, 2))
        {
            return false;
        }
        
        return await BeginRefresh(true);
    }

    public async Task<bool> BeginRefresh(bool isOnboarding=false)
    {
        var welcomeWin = IAppHost.GetService<WelcomeWindow>();
        welcomeWin.ViewModel.RefreshingScopes =
            ConfigureFileHelper.CopyObject(SettingsService.Settings.RefreshingScopes);
        welcomeWin.SetWelcomeExperience(true, isOnboarding, false);
        await welcomeWin.ShowModal();
        if (!isOnboarding)
        {
            return false;
        }

        return welcomeWin.ViewModel is { IsWizardCompleted: false };
    }
}
