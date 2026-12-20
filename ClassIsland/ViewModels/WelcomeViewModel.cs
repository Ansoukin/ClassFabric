using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using ClassIsland.Assets.Localization.Windows.Welcome;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Models;
using ClassIsland.Models.Refreshing;
using ClassIsland.Services;
using ClassIsland.Views;
using ClassIsland.Views.WelcomePages;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ClassIsland.ViewModels;

public sealed partial class OobeStepIndicatorItem(int index) : ObservableObject
{
    public int Index { get; } = index;

    [ObservableProperty] private bool _isActive;
    [ObservableProperty] private bool _isCompleted;
}

public partial class WelcomeViewModel(SettingsService settingsService, ITutorialService tutorialService) : ObservableRecipient
{
    public SettingsService SettingsService { get; } = settingsService;
    public ITutorialService TutorialService { get; } = tutorialService;
    [ObservableProperty] private int _slideIndex = 0;
    [ObservableProperty] private bool _isLicenseAgreed = false;
    [ObservableProperty] private string _license = "";
    [ObservableProperty] private bool _isExitConfirmed = false;
    [ObservableProperty] private int _masterTabIndex = 0;
    [ObservableProperty] private int _flipNextCount = 0;
    [ObservableProperty] private bool _isFlipEnd = false;
    [ObservableProperty] private int _flipIndex = 0;
    [ObservableProperty] private bool _createStartupShortcut = true;
    [ObservableProperty] private bool _createStartMenuShortcut = true;
    [ObservableProperty] private bool _createDesktopShortcut = false;
    [ObservableProperty] private int _slideIndexMaster = 0;
    [ObservableProperty] private bool _registerUrlScheme = true;
    [ObservableProperty] private bool _createClassSwapShortcut = false;
    [ObservableProperty] private bool _requiresRestarting = false;
    [ObservableProperty] private DateTime _singleWeekStartTime = DateTime.Now;
    [ObservableProperty] private Type? _currentPage;
    [ObservableProperty] private bool _canClose = false;
    [ObservableProperty] private bool _isWizardCompleted = false;
    [ObservableProperty] private RefreshingScopes _refreshingScopes = new();
    [ObservableProperty] private bool _isRefreshingInProgress = false;
    [ObservableProperty] private bool _isOnboarding = false;
    [ObservableProperty] private bool _isManuallyRestarted = false;
    [ObservableProperty] private bool _canNavigateBack = false;
    [ObservableProperty] private bool _hasPlayedIntroAnimation = false;
    [ObservableProperty] private int _currentStepIndex = 0;
    [ObservableProperty] private int _totalSteps = 1;
    [ObservableProperty] private double _stepProgressWidth = 0;
    [ObservableProperty] private string _stepCounterText = "";
    [ObservableProperty] private string? _postFinishUri;

    [ObservableProperty] private bool _showWorkspaceLayer = false;
    [ObservableProperty] private bool _showChapterCrumbs = false;
    [ObservableProperty] private bool _showStandaloneBackButton = false;
    [ObservableProperty] private int _currentChapterIndex = 0;
    [ObservableProperty] private bool _isChapter0Current = true;
    [ObservableProperty] private bool _isChapter1Current = false;
    [ObservableProperty] private bool _isChapter2Current = false;
    [ObservableProperty] private bool _isChapter3Current = false;
    [ObservableProperty] private bool _isChapter0Done = false;
    [ObservableProperty] private bool _isChapter1Done = false;
    [ObservableProperty] private bool _isChapter2Done = false;
    [ObservableProperty] private double _connector0Width = 0;
    [ObservableProperty] private double _connector1Width = 0;
    [ObservableProperty] private double _connector2Width = 0;
    [ObservableProperty] private string _chapter0Label = Localization.ChapterStart;
    [ObservableProperty] private string _chapter1Label = Localization.ChapterAgreements;
    [ObservableProperty] private string _chapter2Label = Localization.ChapterPersonalize;
    [ObservableProperty] private string _chapter3Label = Localization.ChapterFinish;

    public ObservableCollection<OobeStepIndicatorItem> StepIndicators { get; } = [];

    public void RefreshChapterLabels()
    {
        Chapter0Label = Localization.ChapterStart;
        Chapter1Label = Localization.ChapterAgreements;
        Chapter2Label = Localization.ChapterPersonalize;
        Chapter3Label = Localization.ChapterFinish;
    }

    public void UpdateStepProgress(int currentIndex, int totalCount, IReadOnlyList<Type>? pages = null)
    {
        TotalSteps = Math.Max(1, totalCount);
        CurrentStepIndex = Math.Clamp(currentIndex, 0, TotalSteps - 1);
        CanNavigateBack = CurrentStepIndex > 0;
        StepProgressWidth = 920.0 * (CurrentStepIndex + 1) / TotalSteps;
        StepCounterText = $"{CurrentStepIndex + 1} / {TotalSteps}";

        if (StepIndicators.Count != TotalSteps)
        {
            StepIndicators.Clear();
            for (var i = 0; i < TotalSteps; i++)
            {
                StepIndicators.Add(new OobeStepIndicatorItem(i));
            }
        }

        for (var i = 0; i < StepIndicators.Count; i++)
        {
            StepIndicators[i].IsActive = i == CurrentStepIndex;
            StepIndicators[i].IsCompleted = i < CurrentStepIndex;
        }

        var pageType = pages != null && CurrentStepIndex < pages.Count
            ? pages[CurrentStepIndex]
            : CurrentPage;

        UpdateShellLayoutState(pageType);
    }

    private void UpdateShellLayoutState(Type? pageType)
    {
        RefreshChapterLabels();

        var isFullStage = pageType == typeof(LanguagePage)
                          || pageType == typeof(WelcomePage)
                          || pageType == typeof(DataTransferPage)
                          || pageType == typeof(FinishPage);
        var isBranchFlow = pageType == typeof(JoinManagementPage)
                           || pageType == typeof(OobeDataTransferPage);
        ShowWorkspaceLayer = !isFullStage;
        ShowStandaloneBackButton = pageType == typeof(DataTransferPage);
        ShowChapterCrumbs = !isFullStage && !isBranchFlow;

        var (chapter, subProgress) = pageType switch
        {
            var t when t == typeof(LanguagePage) || t == typeof(WelcomePage) => (0, 0.0),
            var t when t == typeof(LicensePage) || t == typeof(JoinManagementPage) => (1, 0.5),
            var t when t == typeof(RefreshingPage) => (1, 0.5),
            var t when t == typeof(GeneralPage) => (2, 0.25),
            var t when t == typeof(ColorThemePage) => (2, 0.50),
            var t when t == typeof(AppearancePage) => (2, 0.75),
            var t when t == typeof(SystemPage) || t == typeof(DataTransferPage) || t == typeof(OobeDataTransferPage) => (3, 0.5),
            var t when t == typeof(FinishPage) => (3, 1.0),
            _ => (0, 0.0)
        };

        CurrentChapterIndex = chapter;
        IsChapter0Current = chapter == 0;
        IsChapter1Current = chapter == 1;
        IsChapter2Current = chapter == 2;
        IsChapter3Current = chapter == 3;
        IsChapter0Done = chapter > 0;
        IsChapter1Done = chapter > 1;
        IsChapter2Done = chapter > 2;

        const double maxConn = 24.0;
        Connector0Width = chapter > 0 ? maxConn : chapter == 0 ? maxConn * subProgress : 0;
        Connector1Width = chapter > 1 ? maxConn : chapter == 1 ? maxConn * subProgress : 0;
        Connector2Width = chapter > 2 ? maxConn : chapter == 2 ? maxConn * subProgress : 0;
    }
}
