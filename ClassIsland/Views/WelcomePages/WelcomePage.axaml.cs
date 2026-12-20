using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using ClassIsland.Core;
using ClassIsland.ViewModels;

namespace ClassIsland.Views.WelcomePages;

public partial class WelcomePage : UserControl, IWelcomePage
{
    private const double ClassicButtonWidth = 42.0;
    private const double ExpandedButtonWidth = 196.0;

    private static readonly Easing EaseSpring = new SplineEasing(0.34, 1.45, 0.64, 1);
    private static readonly Easing EaseFluent = new SplineEasing(0.16, 1, 0.3, 1);
    private static readonly Easing EaseSoft = new SplineEasing(0.22, 1, 0.36, 1);

    public WelcomeViewModel ViewModel { get; set; } = null!;

    private CancellationTokenSource? _ctaMorphCts;
    private bool _skipCtaMorph;
    private bool _classicButtonReady;
    private bool _hasMorphedToModern;

    public WelcomePage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.HasPlayedIntroAnimation == true)
        {
            _skipCtaMorph = true;
            Intro.ShowInstant();
        }
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        _ctaMorphCts?.Cancel();
        ClassicPulseRing.Classes.Remove("pulsing");
    }

    private void ButtonNext_OnClick(object? sender, RoutedEventArgs e)
    {
        WelcomeWindow.WelcomeNavigateForwardCommand.Execute(this);
    }

    private void StartSetupButton_OnPointerEntered(object? sender, PointerEventArgs e)
    {
        TriggerModernMorphIfReady();
    }

    private void StartSetupButton_OnGotFocus(object? sender, FocusChangedEventArgs e)
    {
        TriggerModernMorphIfReady();
    }

    private async void TriggerModernMorphIfReady()
    {
        if (!_classicButtonReady || _hasMorphedToModern)
        {
            return;
        }

        _hasMorphedToModern = true;
        ClassicPulseRing.Classes.Remove("pulsing");
        ClassicPulseRing.Opacity = 0;

        await PlayModernButtonExpandAsync();
    }

    private async void Intro_OnAnimationEnd(object? sender, EventArgs e)
    {
        if (ViewModel != null)
        {
            ViewModel.HasPlayedIntroAnimation = true;
        }

        LogoHalo.Classes.Add("anim");
        WelcomeTaglineText.Classes.Add("anim");
        BottomDock.Classes.Add("anim");

        if (_skipCtaMorph)
        {
            SetExpandedButtonImmediate();
            return;
        }

        await PlayClassicButtonRevealAsync();
    }

    private void SetExpandedButtonImmediate()
    {
        _classicButtonReady = true;
        _hasMorphedToModern = true;
        ClassicPulseRing.Classes.Remove("pulsing");
        ClassicPulseRing.Opacity = 0;

        StartSetupButton.Width = ExpandedButtonWidth;
        StartSetupButton.Opacity = 1;
        StartSetupButton.Classes.Add("expanded");
        if (StartSetupButton.RenderTransform is ScaleTransform scale)
        {
            scale.ScaleX = 1;
            scale.ScaleY = 1;
        }

        StartClassicArrow.Opacity = 0;
        StartExpandedContent.Opacity = 1;
        if (StartExpandedContent.RenderTransform is TranslateTransform translate)
        {
            translate.X = 0;
        }
    }

    private async Task PlayClassicButtonRevealAsync()
    {
        _ctaMorphCts?.Cancel();
        var cts = new CancellationTokenSource();
        _ctaMorphCts = cts;
        var ct = cts.Token;

        _classicButtonReady = false;
        _hasMorphedToModern = false;
        StartSetupButton.Classes.Remove("expanded");
        StartSetupButton.Width = ClassicButtonWidth;
        StartSetupButton.Opacity = 0;
        StartClassicArrow.Opacity = 1;
        StartExpandedContent.Opacity = 0;

        try
        {
            var popClassic = new Animation
            {
                Delay = TimeSpan.FromMilliseconds(100),
                Duration = TimeSpan.FromMilliseconds(420),
                Easing = EaseSpring,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0),
                        Setters =
                        {
                            new Setter(OpacityProperty, 0.0),
                            new Setter(ScaleTransform.ScaleXProperty, 0.68),
                            new Setter(ScaleTransform.ScaleYProperty, 0.68)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1),
                        Setters =
                        {
                            new Setter(OpacityProperty, 1.0),
                            new Setter(ScaleTransform.ScaleXProperty, 1.0),
                            new Setter(ScaleTransform.ScaleYProperty, 1.0)
                        }
                    }
                }
            };

            await popClassic.RunAsync(StartSetupButton, ct);
            if (ct.IsCancellationRequested)
            {
                return;
            }

            StartSetupButton.Opacity = 1;
            if (StartSetupButton.RenderTransform is ScaleTransform scale)
            {
                scale.ScaleX = 1;
                scale.ScaleY = 1;
            }

            _classicButtonReady = true;
            if (StartSetupButton.IsPointerOver)
            {
                TriggerModernMorphIfReady();
            }
            else
            {
                ClassicPulseRing.Classes.Add("pulsing");
            }
        }
        catch (TaskCanceledException)
        {
        }
    }

    private async Task PlayModernButtonExpandAsync()
    {
        _ctaMorphCts?.Cancel();
        var cts = new CancellationTokenSource();
        _ctaMorphCts = cts;
        var ct = cts.Token;

        try
        {
            StartSetupButton.Classes.Add("expanded");

            var expandWidth = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(720),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(WidthProperty, ClassicButtonWidth) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(WidthProperty, ExpandedButtonWidth) } }
                }
            };

            var classicArrowOut = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(320),
                Easing = EaseSoft,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0),
                        Setters =
                        {
                            new Setter(OpacityProperty, 1.0),
                            new Setter(TranslateTransform.XProperty, 0.0)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1),
                        Setters =
                        {
                            new Setter(OpacityProperty, 0.0),
                            new Setter(TranslateTransform.XProperty, 30.0)
                        }
                    }
                }
            };

            var expandedContentIn = new Animation
            {
                Delay = TimeSpan.FromMilliseconds(240),
                Duration = TimeSpan.FromMilliseconds(440),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0),
                        Setters =
                        {
                            new Setter(OpacityProperty, 0.0),
                            new Setter(TranslateTransform.XProperty, -12.0)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1),
                        Setters =
                        {
                            new Setter(OpacityProperty, 1.0),
                            new Setter(TranslateTransform.XProperty, 0.0)
                        }
                    }
                }
            };

            await Task.WhenAll(
                expandWidth.RunAsync(StartSetupButton, ct),
                classicArrowOut.RunAsync(StartClassicArrow, ct),
                expandedContentIn.RunAsync(StartExpandedContent, ct));

            if (!ct.IsCancellationRequested)
            {
                SetExpandedButtonImmediate();
            }
        }
        catch (TaskCanceledException)
        {
        }
    }

    private void ButtonDataMigration_OnClick(object? sender, RoutedEventArgs e)
    {
        var welcomeWindow = this.FindAncestorOfType<WelcomeWindow>();
        welcomeWindow?.NavigateToBranch(typeof(LanguagePage), typeof(WelcomePage), typeof(LicensePage), typeof(OobeDataTransferPage));
    }

    private void ButtonJoinManagement_OnClick(object? sender, RoutedEventArgs e)
    {
        var welcomeWindow = this.FindAncestorOfType<WelcomeWindow>();
        welcomeWindow?.NavigateToBranch(typeof(LanguagePage), typeof(WelcomePage), typeof(JoinManagementPage));
    }

    private void ButtonEnterRecovery_OnClick(object? sender, RoutedEventArgs e)
    {
        AppBase.Current.Restart(["-m", "-r"]);
    }
}
