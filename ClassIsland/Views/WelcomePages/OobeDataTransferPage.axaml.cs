using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using ClassIsland.Assets.Localization.Views.DataTransfer;
using ClassIsland.Core;
using ClassIsland.Core.Extensions.UI;
using ClassIsland.Core.Helpers.UI;
using ClassIsland.Core.Icons;
using ClassIsland.Enums;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Shared;
using ClassIsland.ViewModels;
using FluentAvalonia.UI.Controls;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Views.WelcomePages;

public partial class OobeDataTransferPage : UserControl, IWelcomePage
{
    private static readonly Easing EaseFluent = new SplineEasing(0.16, 1, 0.3, 1);

    public WelcomeViewModel ViewModel { get; set; } = null!;

    private string? _selectedSource;
    private string? _hoveredSource;
    private string _sourcePath = "";
    private bool _isWorking;
    private CancellationTokenSource? _cardAnimCts;

    public OobeDataTransferPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        UpdateStepVisuals();
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        _cardAnimCts?.Cancel();
    }

    private void SourceCard_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string source })
        {
            return;
        }

        _selectedSource = source;
        _sourcePath = "";
        ErrorInfoBar.IsOpen = false;
        UpdateStepVisuals();
    }

    private void SourceCard_OnPointerEntered(object? sender, PointerEventArgs e)
    {
        if (sender is Button { Tag: string source })
        {
            _hoveredSource = source;
            ApplyStageSource(source);
            AnimateCardsToState();
        }
    }

    private void SourceCard_OnPointerExited(object? sender, PointerEventArgs e)
    {
        _hoveredSource = null;
        ApplyStageSource(_selectedSource);
        AnimateCardsToState();
    }

    private void ButtonChangeSource_OnClick(object? sender, RoutedEventArgs e)
    {
        if (_isWorking)
        {
            return;
        }

        _selectedSource = null;
        _sourcePath = "";
        ErrorInfoBar.IsOpen = false;
        UpdateStepVisuals();
    }

    private async void ButtonBrowseSource_OnClick(object? sender, RoutedEventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel == null || string.IsNullOrEmpty(_selectedSource))
        {
            return;
        }

        ErrorInfoBar.IsOpen = false;
        PopupHelper.DisableAllPopups();
        try
        {
            if (_selectedSource == "cf2")
            {
                var files = await PlatformServices.FilePickerService.OpenFilesPickerAsync(new FilePickerOpenOptions
                {
                    Title = Localization.PickerTitleFromClassIsland2,
                    FileTypeFilter =
                    [
                        new FilePickerFileType(Localization.FileTypeClassIslandData)
                        {
                            Patterns = ["*.cidata"]
                        }
                    ]
                }, topLevel);
                if (files.Count > 0)
                {
                    _sourcePath = files[0] ?? "";
                }
            }
            else if (_selectedSource == "ci1")
            {
                var files = await PlatformServices.FilePickerService.OpenFilesPickerAsync(new FilePickerOpenOptions
                {
                    Title = Localization.PickerTitleFromClassIsland,
                    FileTypeFilter =
                    [
                        new FilePickerFileType(Localization.FileTypeClassIslandExecutable)
                        {
                            Patterns = ["ClassIsland.exe"]
                        }
                    ]
                }, topLevel);
                if (files.Count > 0)
                {
                    _sourcePath = Path.GetDirectoryName(files[0]) ?? "";
                }
            }
            else if (_selectedSource == "cw1")
            {
                var folders = await PlatformServices.FilePickerService.OpenFoldersPickerAsync(new FolderPickerOpenOptions
                {
                    Title = Localization.PickerTitleFromClassWidgets
                }, topLevel);
                if (folders.Count > 0)
                {
                    _sourcePath = folders[0] ?? "";
                }
            }
        }
        finally
        {
            PopupHelper.RestoreAllPopups();
        }

        UpdateStepVisuals();
    }

    private async void ButtonStartImport_OnClick(object? sender, RoutedEventArgs e)
    {
        if (_isWorking || string.IsNullOrWhiteSpace(_selectedSource) || string.IsNullOrWhiteSpace(_sourcePath))
        {
            return;
        }

        var isProfile = ToggleProfile.IsChecked == true;
        var isSettings = ToggleSettings.IsChecked == true;
        var isOther = ToggleOtherConfig.IsChecked == true;

        var content = _selectedSource == "cw1"
            ? Localization.RestartToContinueApplyContent
            : Localization.RestartToContinueImportContent;

        var dialogResult = await new FAContentDialog
        {
            Title = Localization.RestartToContinueTitle,
            Content = content,
            PrimaryButtonText = Localization.RestartAndContinue,
            SecondaryButtonText = Localization.Cancel,
            DefaultButton = FAContentDialogButton.Primary
        }.ShowAsyncAuto(TopLevel.GetTopLevel(this));

        if (dialogResult != FAContentDialogResult.Primary)
        {
            return;
        }

        if (_selectedSource is "cf2" or "ci1")
        {
            var entry = ImportEntries.None;
            if (isProfile) entry |= ImportEntries.Profiles;
            if (isSettings) entry |= ImportEntries.Settings;
            if (isOther) entry |= ImportEntries.OtherConfig;

            var flag = _selectedSource == "cf2" ? "--importV2" : "--importV1";
            AppBase.Current.Restart([flag, _sourcePath, "-m", "--importEntries", ((int)entry).ToString()]);
            return;
        }

        _isWorking = true;
        ErrorInfoBar.IsOpen = false;
        UpdateStepVisuals();

        try
        {
            var importer = new DataTransferPage();
            await Task.Run(() => importer.ExecuteClassWidgetsImport(_sourcePath, isProfile, isSettings, isOther));
            AppBase.Current.Restart(["-m", "--importComplete"]);
        }
        catch (Exception ex)
        {
            IAppHost.TryGetService<ILogger<OobeDataTransferPage>>()?.LogError(ex, "OOBE 导入数据时发生错误");
            ErrorInfoBar.Message = $"{Localization.UnexpectedImportError}: {ex.Message}";
            ErrorInfoBar.IsOpen = true;
            _isWorking = false;
            UpdateStepVisuals();
        }
    }

    private void ImportToggle_OnIsCheckedChanged(object? sender, RoutedEventArgs e)
    {
        AnimateCardsToState();
    }

    private static TranslateTransform GetTranslate(Control control)
    {
        if (control.RenderTransform is TranslateTransform t)
        {
            return t;
        }

        if (control.RenderTransform is TransformGroup group)
        {
            foreach (var child in group.Children)
            {
                if (child is TranslateTransform gt)
                {
                    return gt;
                }
            }
        }

        var created = new TranslateTransform();
        control.RenderTransform = created;
        return created;
    }

    private static RotateTransform GetRotate(Control control)
    {
        if (control.RenderTransform is RotateTransform r)
        {
            return r;
        }

        if (control.RenderTransform is TransformGroup group)
        {
            foreach (var child in group.Children)
            {
                if (child is RotateTransform gr)
                {
                    return gr;
                }
            }
        }

        var created = new RotateTransform();
        control.RenderTransform = created;
        return created;
    }

    private async void AnimateCardsToState()
    {
        if (!IsLoaded)
        {
            return;
        }

        _cardAnimCts?.Cancel();
        var cts = new CancellationTokenSource();
        _cardAnimCts = cts;
        var ct = cts.Token;

        var hasSource = !string.IsNullOrEmpty(_selectedSource);
        var hasPath = !string.IsNullOrWhiteSpace(_sourcePath);
        var fanned = (!string.IsNullOrEmpty(_hoveredSource) || hasSource) && !hasPath;

        var profileOn = !hasSource || ToggleProfile.IsChecked == true;
        var settingsOn = !hasSource || ToggleSettings.IsChecked == true;
        var otherOn = !hasSource || ToggleOtherConfig.IsChecked == true;

        CardProfile.Classes.Remove("idle-float");
        CardSettings.Classes.Remove("idle-sway");
        CardOther.Classes.Remove("idle-sway");

        var profileTranslate = GetTranslate(CardProfile);
        var settingsTranslate = GetTranslate(CardSettings);
        var settingsRotate = GetRotate(CardSettings);
        var otherTranslate = GetTranslate(CardOther);
        var otherRotate = GetRotate(CardOther);

        var profileY = !profileOn ? 36.0 : hasPath ? 24.0 : fanned ? -8.0 : 0.0;
        var profileOpacity = profileOn ? 1.0 : 0.22;

        var settingsX = !settingsOn ? -24.0 : hasPath ? -22.0 : fanned ? -56.0 : -46.0;
        var settingsY = !settingsOn ? 36.0 : hasPath ? 28.0 : fanned ? -4.0 : 4.0;
        var settingsAngle = !settingsOn ? -6.0 : hasPath ? -5.0 : fanned ? -16.0 : -13.0;
        var settingsOpacity = settingsOn ? 0.96 : 0.22;

        var otherX = !otherOn ? 24.0 : hasPath ? 22.0 : fanned ? 56.0 : 46.0;
        var otherY = !otherOn ? 36.0 : hasPath ? 28.0 : fanned ? -4.0 : 4.0;
        var otherAngle = !otherOn ? 6.0 : hasPath ? 5.0 : fanned ? 16.0 : 13.0;
        var otherOpacity = otherOn ? 0.96 : 0.22;

        try
        {
            var animProfile = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(360),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0),
                        Setters =
                        {
                            new Setter(OpacityProperty, CardProfile.Opacity),
                            new Setter(TranslateTransform.YProperty, profileTranslate.Y)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1),
                        Setters =
                        {
                            new Setter(OpacityProperty, profileOpacity),
                            new Setter(TranslateTransform.YProperty, profileY)
                        }
                    }
                }
            };

            var animSettings = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(380),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0),
                        Setters =
                        {
                            new Setter(OpacityProperty, CardSettings.Opacity),
                            new Setter(TranslateTransform.XProperty, settingsTranslate.X),
                            new Setter(TranslateTransform.YProperty, settingsTranslate.Y),
                            new Setter(RotateTransform.AngleProperty, settingsRotate.Angle)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1),
                        Setters =
                        {
                            new Setter(OpacityProperty, settingsOpacity),
                            new Setter(TranslateTransform.XProperty, settingsX),
                            new Setter(TranslateTransform.YProperty, settingsY),
                            new Setter(RotateTransform.AngleProperty, settingsAngle)
                        }
                    }
                }
            };

            var animOther = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(380),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0),
                        Setters =
                        {
                            new Setter(OpacityProperty, CardOther.Opacity),
                            new Setter(TranslateTransform.XProperty, otherTranslate.X),
                            new Setter(TranslateTransform.YProperty, otherTranslate.Y),
                            new Setter(RotateTransform.AngleProperty, otherRotate.Angle)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1),
                        Setters =
                        {
                            new Setter(OpacityProperty, otherOpacity),
                            new Setter(TranslateTransform.XProperty, otherX),
                            new Setter(TranslateTransform.YProperty, otherY),
                            new Setter(RotateTransform.AngleProperty, otherAngle)
                        }
                    }
                }
            };

            await Task.WhenAll(
                animProfile.RunAsync(CardProfile, ct),
                animSettings.RunAsync(CardSettings, ct),
                animOther.RunAsync(CardOther, ct));

            if (!ct.IsCancellationRequested)
            {
                CardProfile.Opacity = profileOpacity;
                profileTranslate.Y = profileY;
                CardSettings.Opacity = settingsOpacity;
                settingsTranslate.X = settingsX;
                settingsTranslate.Y = settingsY;
                settingsRotate.Angle = settingsAngle;
                CardOther.Opacity = otherOpacity;
                otherTranslate.X = otherX;
                otherTranslate.Y = otherY;
                otherRotate.Angle = otherAngle;

                var allowIdle = !hasPath && !fanned;
                CardProfile.Classes.Set("idle-float", allowIdle && profileOn);
                CardSettings.Classes.Set("idle-sway", allowIdle && settingsOn);
                CardOther.Classes.Set("idle-sway", allowIdle && otherOn);
            }
        }
        catch (TaskCanceledException)
        {
        }
    }

    private void UpdateStepVisuals()
    {
        var hasSource = !string.IsNullOrEmpty(_selectedSource);
        var hasPath = !string.IsNullOrWhiteSpace(_sourcePath);

        SourceSelectPanel.IsVisible = !hasSource;
        ConfigureImportPanel.IsVisible = hasSource;
        ConfigureImportPanel.IsEnabled = !_isWorking;
        ImportProgressBar.IsVisible = _isWorking;

        ChangeSourceButton.IsVisible = hasSource && !_isWorking;
        StepLayout.ShowBackButton = !hasSource;
        StartImportButton.IsVisible = hasSource;
        StartImportButton.IsEnabled = hasPath && !_isWorking;

        StepLayout.Description = _selectedSource switch
        {
            "cf2" => "ClassFabric 2.x",
            "ci1" => "ClassIsland 1.7.0.x",
            "cw1" => "Class Widgets 1.2",
            _ => Localization.ImportTab
        };

        SelectedPathText.Text = hasPath
            ? Path.GetFileName(_sourcePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            : Localization.BrowseHeader;
        SelectedPathText.Opacity = hasPath ? 0.94 : 0.65;

        ApplyStageSource(_selectedSource);
        MigrationStage.Classes.Set("ready", hasPath);
        AnimateCardsToState();
    }

    private void ApplyStageSource(string? source)
    {
        var hasSource = !string.IsNullOrEmpty(source);
        MigrationStage.Classes.Set("sourced", hasSource);

        switch (source)
        {
            case "cf2":
                StageSourceLogo.IsVisible = true;
                StageSourceIcon.IsVisible = false;
                StageSourceTag.Text = "*.cidata";
                break;
            case "ci1":
                StageSourceLogo.IsVisible = true;
                StageSourceIcon.IsVisible = false;
                StageSourceTag.Text = "ClassIsland.exe";
                break;
            case "cw1":
                StageSourceLogo.IsVisible = false;
                StageSourceIcon.IsVisible = true;
                StageSourceIcon.Glyph = FluentIcons.AppsRegular;
                StageSourceTag.Text = "config/";
                break;
            default:
                StageSourceLogo.IsVisible = false;
                StageSourceIcon.IsVisible = false;
                break;
        }
    }
}
