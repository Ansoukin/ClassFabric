using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using ClassIsland.Assets.Localization.Windows.Welcome;
using ClassIsland.ViewModels;

namespace ClassIsland.Views.WelcomePages;

public partial class SystemPage : UserControl, IWelcomePage
{
    private static readonly Easing EaseFluent = new SplineEasing(0.16, 1, 0.3, 1);
    private static readonly Easing EaseLinear = new LinearEasing();

    public WelcomeViewModel ViewModel { get; set; } = null!;

    private string? _focusedItem;
    private CancellationTokenSource? _bootAnimCts;
    private CancellationTokenSource? _urlAnimCts;

    public SystemPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        DeskTaskbarClock.Text = DateTime.Now.ToString("HH:mm");

        if (ViewModel != null)
        {
            ViewModel.PropertyChanged -= ViewModelOnPropertyChanged;
            ViewModel.PropertyChanged += ViewModelOnPropertyChanged;
        }

        UpdateDesktopStage();
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        _bootAnimCts?.Cancel();
        _urlAnimCts?.Cancel();
        DeskBootOverlay.Opacity = 0;
        DeskBootSpinnerFade.Opacity = 0;
        DeskUrlCursor.Opacity = 0;
        DeskUrlClickRipple.Opacity = 0;
        DeskBootIsland.Classes.Remove("show");
        if (ViewModel != null)
        {
            ViewModel.PropertyChanged -= ViewModelOnPropertyChanged;
        }
    }

    private void ViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WelcomeViewModel.CreateDesktopShortcut)
            or nameof(WelcomeViewModel.CreateStartMenuShortcut)
            or nameof(WelcomeViewModel.CreateClassSwapShortcut)
            or nameof(WelcomeViewModel.CreateStartupShortcut)
            or nameof(WelcomeViewModel.RegisterUrlScheme))
        {
            UpdateDesktopStage();

            if (e.PropertyName == nameof(WelcomeViewModel.CreateStartupShortcut))
            {
                PlayBootPreview();
            }
            else if (e.PropertyName == nameof(WelcomeViewModel.RegisterUrlScheme))
            {
                PlayUrlPreview();
            }
        }
    }

    private void TileDesktop_OnClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel != null)
        {
            ViewModel.CreateDesktopShortcut = !ViewModel.CreateDesktopShortcut;
        }
    }

    private void TileStartMenu_OnClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel != null)
        {
            ViewModel.CreateStartMenuShortcut = !ViewModel.CreateStartMenuShortcut;
        }
    }

    private void TileClassSwap_OnClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { RegisterUrlScheme: true })
        {
            ViewModel.CreateClassSwapShortcut = !ViewModel.CreateClassSwapShortcut;
        }
    }

    private void Desktop_OnPointerEntered(object? sender, PointerEventArgs e) => SetFocus("desktop", Localization.SystemCaptionDesktop);
    private void StartMenu_OnPointerEntered(object? sender, PointerEventArgs e) => SetFocus("start", Localization.SystemCaptionStartMenu);
    private void ClassSwap_OnPointerEntered(object? sender, PointerEventArgs e) => SetFocus("swap", Localization.SystemCaptionClassSwap);

    private void AutoStart_OnPointerEntered(object? sender, PointerEventArgs e)
    {
        var changed = _focusedItem != "autostart";
        SetFocus("autostart", Localization.SystemCaptionAutoStart);
        if (changed)
        {
            PlayBootPreview();
        }
    }

    private void UrlScheme_OnPointerEntered(object? sender, PointerEventArgs e)
    {
        var changed = _focusedItem != "url";
        SetFocus("url", Localization.SystemCaptionUrlScheme);
        if (changed)
        {
            PlayUrlPreview();
        }
    }

    private void Option_OnPointerExited(object? sender, PointerEventArgs e)
    {
        _bootAnimCts?.Cancel();
        _urlAnimCts?.Cancel();
        DeskBootOverlay.Opacity = 0;
        DeskBootSpinnerFade.Opacity = 0;
        DeskUrlCursor.Opacity = 0;
        DeskUrlClickRipple.Opacity = 0;
        DeskBootIsland.Classes.Remove("show");
        SetFocus(null, "");
    }

    private void SetFocus(string? key, string caption)
    {
        _focusedItem = key;
        StepLayout.Caption = caption;
        UpdateDesktopStage();
    }

    private void UpdateDesktopStage()
    {
        if (ViewModel == null)
        {
            return;
        }

        var desktopOn = ViewModel.CreateDesktopShortcut;
        var swapOn = ViewModel.CreateClassSwapShortcut && ViewModel.RegisterUrlScheme;
        var startOn = ViewModel.CreateStartMenuShortcut;
        var autoOn = ViewModel.CreateStartupShortcut;

        TileClassSwap.Classes.Set("selected", swapOn);

        DeskIconApp.Classes.Set("show", desktopOn);
        DeskIconApp.Classes.Set("ghost", !desktopOn && _focusedItem == "desktop");
        DeskIconApp.Classes.Set("lit", _focusedItem == "desktop");

        DeskIconSwap.Classes.Set("show", swapOn);
        DeskIconSwap.Classes.Set("ghost", !swapOn && _focusedItem == "swap");
        DeskIconSwap.Classes.Set("lit", _focusedItem == "swap");

        DeskTrayIndicator.Classes.Set("show", autoOn);
        if (_focusedItem is not ("autostart" or "url"))
        {
            DeskBootIsland.Classes.Remove("show");
        }

        DeskStartMenu.Classes.Set("show", _focusedItem == "start");
        StartMenuAppPin.Opacity = startOn ? 1.0 : 0.28;

        DeskProtocolWindow.Classes.Set("show", _focusedItem == "url");
        DeskScrim.Classes.Set("spot", _focusedItem != null);
    }

    private async void PlayBootPreview()
    {
        if (!IsLoaded)
        {
            return;
        }

        _bootAnimCts?.Cancel();
        var cts = new CancellationTokenSource();
        _bootAnimCts = cts;
        var ct = cts.Token;

        DeskBootIsland.Classes.Remove("show");
        DeskBootOverlay.Opacity = 0;
        DeskBootSpinnerFade.Opacity = 0;

        try
        {
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Render);
            if (ct.IsCancellationRequested)
            {
                return;
            }

            var overlayAnim = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(1450),
                Easing = EaseLinear,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0.0), Setters = { new Setter(OpacityProperty, 0.0) } },
                    new KeyFrame { Cue = new Cue(0.12), Setters = { new Setter(OpacityProperty, 1.0) } },
                    new KeyFrame { Cue = new Cue(0.82), Setters = { new Setter(OpacityProperty, 1.0) } },
                    new KeyFrame { Cue = new Cue(1.0), Setters = { new Setter(OpacityProperty, 0.0) } }
                }
            };

            var spinnerFadeAnim = new Animation
            {
                Delay = TimeSpan.FromMilliseconds(180),
                Duration = TimeSpan.FromMilliseconds(1020),
                Easing = EaseLinear,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0.0), Setters = { new Setter(OpacityProperty, 0.0) } },
                    new KeyFrame { Cue = new Cue(0.16), Setters = { new Setter(OpacityProperty, 1.0) } },
                    new KeyFrame { Cue = new Cue(0.84), Setters = { new Setter(OpacityProperty, 1.0) } },
                    new KeyFrame { Cue = new Cue(1.0), Setters = { new Setter(OpacityProperty, 0.0) } }
                }
            };

            var spinRotateAnim = new Animation
            {
                Delay = TimeSpan.FromMilliseconds(180),
                Duration = TimeSpan.FromMilliseconds(1020),
                Easing = EaseLinear,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0.0), Setters = { new Setter(RotateTransform.AngleProperty, 0.0) } },
                    new KeyFrame { Cue = new Cue(1.0), Setters = { new Setter(RotateTransform.AngleProperty, 720.0) } }
                }
            };

            var overlayTask = overlayAnim.RunAsync(DeskBootOverlay, ct);
            var fadeTask = spinnerFadeAnim.RunAsync(DeskBootSpinnerFade, ct);
            var spinTask = spinRotateAnim.RunAsync(DeskBootSpinner, ct);

            await Task.Delay(1220, ct);
            if (!ct.IsCancellationRequested && _focusedItem == "autostart" && ViewModel?.CreateStartupShortcut == true)
            {
                DeskBootIsland.Classes.Add("show");
            }

            await Task.WhenAll(overlayTask, fadeTask, spinTask);
            if (!ct.IsCancellationRequested)
            {
                DeskBootOverlay.Opacity = 0;
                DeskBootSpinnerFade.Opacity = 0;
            }
        }
        catch (TaskCanceledException)
        {
        }
    }

    private async void PlayUrlPreview()
    {
        if (!IsLoaded)
        {
            return;
        }

        _urlAnimCts?.Cancel();
        var cts = new CancellationTokenSource();
        _urlAnimCts = cts;
        var ct = cts.Token;

        DeskBootIsland.Classes.Remove("show");
        DeskUrlCursor.Opacity = 0;
        DeskUrlClickRipple.Opacity = 0;

        try
        {
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Render);
            if (ct.IsCancellationRequested)
            {
                return;
            }

            var cursorGlide = new Animation
            {
                Delay = TimeSpan.FromMilliseconds(140),
                Duration = TimeSpan.FromMilliseconds(480),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0.0),
                        Setters =
                        {
                            new Setter(OpacityProperty, 0.0),
                            new Setter(TranslateTransform.XProperty, 54.0),
                            new Setter(TranslateTransform.YProperty, 36.0),
                            new Setter(ScaleTransform.ScaleXProperty, 1.0),
                            new Setter(ScaleTransform.ScaleYProperty, 1.0)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1.0),
                        Setters =
                        {
                            new Setter(OpacityProperty, 1.0),
                            new Setter(TranslateTransform.XProperty, 0.0),
                            new Setter(TranslateTransform.YProperty, 0.0),
                            new Setter(ScaleTransform.ScaleXProperty, 1.0),
                            new Setter(ScaleTransform.ScaleYProperty, 1.0)
                        }
                    }
                }
            };

            await cursorGlide.RunAsync(DeskUrlCursor, ct);
            if (ct.IsCancellationRequested)
            {
                return;
            }

            var cursorClick = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(220),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0.0), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1.0), new Setter(ScaleTransform.ScaleYProperty, 1.0) } },
                    new KeyFrame { Cue = new Cue(0.45), Setters = { new Setter(ScaleTransform.ScaleXProperty, 0.78), new Setter(ScaleTransform.ScaleYProperty, 0.78) } },
                    new KeyFrame { Cue = new Cue(1.0), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1.0), new Setter(ScaleTransform.ScaleYProperty, 1.0) } }
                }
            };

            var buttonPress = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(240),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0.0), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1.0), new Setter(ScaleTransform.ScaleYProperty, 1.0) } },
                    new KeyFrame { Cue = new Cue(0.45), Setters = { new Setter(ScaleTransform.ScaleXProperty, 0.93), new Setter(ScaleTransform.ScaleYProperty, 0.93) } },
                    new KeyFrame { Cue = new Cue(1.0), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1.0), new Setter(ScaleTransform.ScaleYProperty, 1.0) } }
                }
            };

            var rippleAnim = new Animation
            {
                Delay = TimeSpan.FromMilliseconds(70),
                Duration = TimeSpan.FromMilliseconds(380),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0.0),
                        Setters =
                        {
                            new Setter(OpacityProperty, 0.9),
                            new Setter(ScaleTransform.ScaleXProperty, 0.45),
                            new Setter(ScaleTransform.ScaleYProperty, 0.45)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1.0),
                        Setters =
                        {
                            new Setter(OpacityProperty, 0.0),
                            new Setter(ScaleTransform.ScaleXProperty, 2.2),
                            new Setter(ScaleTransform.ScaleYProperty, 2.2)
                        }
                    }
                }
            };

            await Task.WhenAll(
                cursorClick.RunAsync(DeskUrlCursor, ct),
                buttonPress.RunAsync(DeskUrlLinkButton, ct),
                rippleAnim.RunAsync(DeskUrlClickRipple, ct));

            if (ct.IsCancellationRequested)
            {
                return;
            }

            if (_focusedItem == "url" && ViewModel?.RegisterUrlScheme == true)
            {
                DeskBootIsland.Classes.Add("show");
            }

            var cursorFadeOut = new Animation
            {
                Delay = TimeSpan.FromMilliseconds(160),
                Duration = TimeSpan.FromMilliseconds(240),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0.0), Setters = { new Setter(OpacityProperty, 1.0) } },
                    new KeyFrame { Cue = new Cue(1.0), Setters = { new Setter(OpacityProperty, 0.0) } }
                }
            };

            await cursorFadeOut.RunAsync(DeskUrlCursor, ct);
            if (!ct.IsCancellationRequested)
            {
                DeskUrlCursor.Opacity = 0;
                DeskUrlClickRipple.Opacity = 0;
            }
        }
        catch (TaskCanceledException)
        {
        }
    }
}
