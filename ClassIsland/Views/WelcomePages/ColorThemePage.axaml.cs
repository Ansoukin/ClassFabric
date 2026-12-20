using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using ClassIsland.ViewModels;

namespace ClassIsland.Views.WelcomePages;

public partial class ColorThemePage : UserControl, IWelcomePage
{
    public static int ThemeFollowSystemValue => 0;
    public static int ThemeLightValue => 1;
    public static int ThemeDarkValue => 2;

    private static readonly Easing EaseFluent = new SplineEasing(0.16, 1, 0.3, 1);

    public WelcomeViewModel ViewModel { get; set; } = null!;

    private bool? _lastIsDark;
    private int _lastMode = -1;
    private CancellationTokenSource? _morphCts;
    private CancellationTokenSource? _cardCts;

    public ColorThemePage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        ActualThemeVariantChanged += OnActualThemeVariantChanged;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.SettingsService.Settings is { } settings)
        {
            settings.PropertyChanged -= SettingsOnPropertyChanged;
            settings.PropertyChanged += SettingsOnPropertyChanged;
        }

        _lastMode = -1;
        _lastIsDark = null;
        SyncThemeUi(animate: false);
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        _morphCts?.Cancel();
        _cardCts?.Cancel();
        SunRaysSpin.Classes.Remove("spinning");
        SunHalo.Classes.Remove("light-mode");
        Star1.Classes.Remove("dark-mode");
        Star2.Classes.Remove("dark-mode");
        Star3.Classes.Remove("dark-mode");
        if (ViewModel?.SettingsService.Settings is { } settings)
        {
            settings.PropertyChanged -= SettingsOnPropertyChanged;
        }
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Models.Settings.Theme))
        {
            SyncThemeUi(animate: true);
        }
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs e)
    {
        ApplySunMoonState(ActualThemeVariant == ThemeVariant.Dark, animate: IsLoaded);
    }

    private void ThemeTile_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string raw } && int.TryParse(raw, out var mode) && ViewModel?.SettingsService.Settings is { } settings)
        {
            settings.Theme = mode;
            SyncThemeUi(animate: true);
        }
    }

    private void SyncThemeUi(bool animate)
    {
        var current = ViewModel?.SettingsService.Settings.Theme ?? 0;
        TileSystem.Classes.Set("selected", current == ThemeFollowSystemValue);
        TileLight.Classes.Set("selected", current == ThemeLightValue);
        TileDark.Classes.Set("selected", current == ThemeDarkValue);

        var modeChanged = _lastMode != current;
        _lastMode = current;

        StageSplitDemo.IsVisible = current == ThemeFollowSystemValue;
        StageLightDemo.IsVisible = current == ThemeLightValue;
        StageDarkDemo.IsVisible = current == ThemeDarkValue;

        if (animate && modeChanged && IsLoaded)
        {
            AnimateDemoCardPulse();
        }

        var targetDark = current switch
        {
            1 => false,
            2 => true,
            _ => ActualThemeVariant == ThemeVariant.Dark
        };
        ApplySunMoonState(targetDark, animate);
    }

    private async void AnimateDemoCardPulse()
    {
        _cardCts?.Cancel();
        var cts = new CancellationTokenSource();
        _cardCts = cts;

        try
        {
            var anim = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(320),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0),
                        Setters =
                        {
                            new Setter(OpacityProperty, 0.55),
                            new Setter(TranslateTransform.YProperty, 8.0)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1),
                        Setters =
                        {
                            new Setter(OpacityProperty, 1.0),
                            new Setter(TranslateTransform.YProperty, 0.0)
                        }
                    }
                }
            };
            await anim.RunAsync(StageDemoCard, cts.Token);
        }
        catch (TaskCanceledException)
        {
        }
    }

    private static TranslateTransform GetMoonTranslate(Control control)
    {
        if (control.RenderTransform is TranslateTransform t)
        {
            return t;
        }

        var created = new TranslateTransform();
        control.RenderTransform = created;
        return created;
    }

    private static (ScaleTransform Scale, RotateTransform Rotate) GetRaysTransforms(Control control)
    {
        if (control.RenderTransform is TransformGroup group)
        {
            ScaleTransform? scale = null;
            RotateTransform? rotate = null;
            foreach (var child in group.Children)
            {
                if (child is ScaleTransform s) scale = s;
                else if (child is RotateTransform r) rotate = r;
            }

            if (scale != null && rotate != null)
            {
                return (scale, rotate);
            }
        }

        var newScale = new ScaleTransform(1, 1);
        var newRotate = new RotateTransform(0);
        control.RenderTransform = new TransformGroup { Children = { newScale, newRotate } };
        return (newScale, newRotate);
    }

    private async void ApplySunMoonState(bool isDark, bool animate)
    {
        if (_lastIsDark == isDark)
        {
            return;
        }

        _lastIsDark = isDark;
        _morphCts?.Cancel();

        var moonTranslate = GetMoonTranslate(MoonCutout);
        var (raysScale, raysRotate) = GetRaysTransforms(SunRaysGroup);

        var targetMoonX = isDark ? 0.0 : 38.0;
        var targetMoonY = isDark ? 0.0 : -38.0;
        var targetRaysOpacity = isDark ? 0.0 : 1.0;
        var targetRaysScale = isDark ? 0.45 : 1.0;
        var targetRaysAngle = isDark ? -55.0 : 0.0;

        SunRaysSpin.Classes.Set("spinning", !isDark);
        SunHalo.Classes.Set("light-mode", !isDark);
        if (isDark)
        {
            SunHalo.Opacity = 0;
        }

        Star1.Classes.Set("dark-mode", isDark);
        Star2.Classes.Set("dark-mode", isDark);
        Star3.Classes.Set("dark-mode", isDark);
        if (!isDark)
        {
            Star1.Opacity = 0;
            Star2.Opacity = 0;
            Star3.Opacity = 0;
        }

        if (!animate || !IsLoaded)
        {
            moonTranslate.X = targetMoonX;
            moonTranslate.Y = targetMoonY;
            SunRaysGroup.Opacity = targetRaysOpacity;
            raysScale.ScaleX = targetRaysScale;
            raysScale.ScaleY = targetRaysScale;
            raysRotate.Angle = targetRaysAngle;
            return;
        }

        var cts = new CancellationTokenSource();
        _morphCts = cts;
        var ct = cts.Token;

        try
        {
            var moonAnim = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(520),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0),
                        Setters =
                        {
                            new Setter(TranslateTransform.XProperty, moonTranslate.X),
                            new Setter(TranslateTransform.YProperty, moonTranslate.Y)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1),
                        Setters =
                        {
                            new Setter(TranslateTransform.XProperty, targetMoonX),
                            new Setter(TranslateTransform.YProperty, targetMoonY)
                        }
                    }
                }
            };

            var raysAnim = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(480),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0),
                        Setters =
                        {
                            new Setter(OpacityProperty, SunRaysGroup.Opacity),
                            new Setter(ScaleTransform.ScaleXProperty, raysScale.ScaleX),
                            new Setter(ScaleTransform.ScaleYProperty, raysScale.ScaleY),
                            new Setter(RotateTransform.AngleProperty, raysRotate.Angle)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1),
                        Setters =
                        {
                            new Setter(OpacityProperty, targetRaysOpacity),
                            new Setter(ScaleTransform.ScaleXProperty, targetRaysScale),
                            new Setter(ScaleTransform.ScaleYProperty, targetRaysScale),
                            new Setter(RotateTransform.AngleProperty, targetRaysAngle)
                        }
                    }
                }
            };

            await Task.WhenAll(
                moonAnim.RunAsync(MoonCutout, ct),
                raysAnim.RunAsync(SunRaysGroup, ct));

            if (!ct.IsCancellationRequested)
            {
                moonTranslate.X = targetMoonX;
                moonTranslate.Y = targetMoonY;
                SunRaysGroup.Opacity = targetRaysOpacity;
                raysScale.ScaleX = targetRaysScale;
                raysScale.ScaleY = targetRaysScale;
                raysRotate.Angle = targetRaysAngle;
            }
        }
        catch (TaskCanceledException)
        {
        }
    }
}
