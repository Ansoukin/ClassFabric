using System;
using System.ComponentModel;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using ClassIsland.Assets.Localization.Windows.Welcome;
using ClassIsland.ViewModels;

namespace ClassIsland.Views.WelcomePages;

public partial class GeneralPage : UserControl, IWelcomePage
{
    private static readonly Easing EaseFluent = new SplineEasing(0.16, 1, 0.3, 1);
    private static readonly Easing EaseTear = new SplineEasing(0.32, 0.04, 0.2, 1);
    private static readonly Easing EaseSoft = new SplineEasing(0.22, 1, 0.36, 1);

    public WelcomeViewModel ViewModel { get; set; } = null!;

    private DateTime _thisMonday;
    private DateTime _nextMonday;
    private DateTime _nextTermDate;
    private DateTime? _displayedDate;
    private bool _isCrashFocused;
    private CancellationTokenSource? _calendarFlipCts;
    private CancellationTokenSource? _shieldPaintCts;

    public GeneralPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.SettingsService.Settings is { } settings)
        {
            settings.PropertyChanged -= SettingsOnPropertyChanged;
            settings.PropertyChanged += SettingsOnPropertyChanged;
        }

        InitQuickDates();
        UpdateCalendar(animate: false);
        UpdateShieldState(triggerPaint: true);
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        _calendarFlipCts?.Cancel();
        _shieldPaintCts?.Cancel();
        CalendarFlipSheet.IsVisible = false;
        if (ViewModel?.SettingsService.Settings is { } settings)
        {
            settings.PropertyChanged -= SettingsOnPropertyChanged;
        }
    }

    private void InitQuickDates()
    {
        var today = DateTime.Today;
        _thisMonday = MondayOf(today);
        _nextMonday = _thisMonday.AddDays(7);
        _nextTermDate = NextTermStartDate(today);

        ChipThisMonday.Tag = _thisMonday;
        ChipNextMonday.Tag = _nextMonday;
        ChipNextTerm.Tag = _nextTermDate;
        ChipNextTerm.Content = _nextTermDate.ToString("M", CultureInfo.CurrentUICulture);
    }

    private static DateTime MondayOf(DateTime date)
    {
        var offset = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-offset);
    }

    private static DateTime NextTermStartDate(DateTime today)
    {
        DateTime[] candidates =
        [
            new DateTime(today.Year, 3, 1),
            new DateTime(today.Year, 9, 1),
            new DateTime(today.Year + 1, 3, 1)
        ];

        foreach (var candidate in candidates)
        {
            if (candidate > today)
            {
                return candidate;
            }
        }

        return candidates[^1];
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Models.Settings.SingleWeekStartTime))
        {
            UpdateCalendar(animate: true);
        }
        else if (e.PropertyName == nameof(Models.Settings.IsSentryEnabled))
        {
            UpdateShieldState(triggerPaint: true);
        }
    }

    private async void UpdateCalendar(bool animate)
    {
        var selected = (ViewModel?.SettingsService.Settings.SingleWeekStartTime ?? DateTime.Today).Date;
        var previous = _displayedDate;
        _displayedDate = selected;

        ChipThisMonday.Classes.Set("selected", selected == _thisMonday);
        ChipNextMonday.Classes.Set("selected", selected == _nextMonday);
        ChipNextTerm.Classes.Set("selected", selected == _nextTermDate);

        if (!_isCrashFocused)
        {
            StepLayout.Caption = BuildWeekCaption(selected);
        }

        if (!animate || previous == null || previous.Value == selected)
        {
            _calendarFlipCts?.Cancel();
            CalendarFlipSheet.IsVisible = false;
            ApplyDateToCard(selected);
            return;
        }

        await PlayCalendarFlipAsync(previous.Value, selected);
    }

    private void ApplyDateToCard(DateTime date)
    {
        var culture = CultureInfo.CurrentUICulture;
        CalendarMonthText.Text = date.ToString("Y", culture);
        CalendarDayText.Text = date.Day.ToString(CultureInfo.InvariantCulture);
        CalendarWeekdayText.Text = date.ToString("dddd", culture);
    }

    private void ApplyDateToFlipSheet(DateTime date)
    {
        var culture = CultureInfo.CurrentUICulture;
        FlipMonthText.Text = date.ToString("Y", culture);
        FlipDayText.Text = date.Day.ToString(CultureInfo.InvariantCulture);
        FlipWeekdayText.Text = date.ToString("dddd", culture);
    }

    private async Task PlayCalendarFlipAsync(DateTime fromDate, DateTime toDate)
    {
        _calendarFlipCts?.Cancel();
        var cts = new CancellationTokenSource();
        _calendarFlipCts = cts;
        var ct = cts.Token;

        var forward = toDate >= fromDate;
        CalendarFlipSheet.IsVisible = true;

        try
        {
            if (forward)
            {
                ApplyDateToFlipSheet(fromDate);
                ApplyDateToCard(toDate);

                var tearSheet = new Animation
                {
                    Duration = TimeSpan.FromMilliseconds(420),
                    Easing = EaseTear,
                    FillMode = FillMode.Both,
                    Children =
                    {
                        new KeyFrame
                        {
                            Cue = new Cue(0),
                            Setters =
                            {
                                new Setter(OpacityProperty, 1.0),
                                new Setter(Rotate3DTransform.AngleXProperty, 0.0),
                                new Setter(TranslateTransform.YProperty, 0.0)
                            }
                        },
                        new KeyFrame
                        {
                            Cue = new Cue(0.65),
                            Setters =
                            {
                                new Setter(OpacityProperty, 0.85),
                                new Setter(Rotate3DTransform.AngleXProperty, 82.0),
                                new Setter(TranslateTransform.YProperty, -10.0)
                            }
                        },
                        new KeyFrame
                        {
                            Cue = new Cue(1),
                            Setters =
                            {
                                new Setter(OpacityProperty, 0.0),
                                new Setter(Rotate3DTransform.AngleXProperty, 112.0),
                                new Setter(TranslateTransform.YProperty, -20.0)
                            }
                        }
                    }
                };

                var shade = new Animation
                {
                    Duration = TimeSpan.FromMilliseconds(360),
                    Easing = EaseSoft,
                    FillMode = FillMode.Both,
                    Children =
                    {
                        new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, 0.0) } },
                        new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, 0.24) } }
                    }
                };

                var revealUnder = new Animation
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
                                new Setter(OpacityProperty, 0.8),
                                new Setter(ScaleTransform.ScaleXProperty, 0.965),
                                new Setter(ScaleTransform.ScaleYProperty, 0.965)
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

                await Task.WhenAll(
                    tearSheet.RunAsync(CalendarFlipSheet, ct),
                    shade.RunAsync(CalendarFlipShade, ct),
                    revealUnder.RunAsync(CalendarCard, ct));
            }
            else
            {
                ApplyDateToCard(fromDate);
                ApplyDateToFlipSheet(toDate);

                var foldDown = new Animation
                {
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
                                new Setter(OpacityProperty, 0.25),
                                new Setter(Rotate3DTransform.AngleXProperty, -104.0),
                                new Setter(TranslateTransform.YProperty, -14.0)
                            }
                        },
                        new KeyFrame
                        {
                            Cue = new Cue(1),
                            Setters =
                            {
                                new Setter(OpacityProperty, 1.0),
                                new Setter(Rotate3DTransform.AngleXProperty, 0.0),
                                new Setter(TranslateTransform.YProperty, 0.0)
                            }
                        }
                    }
                };

                var unshade = new Animation
                {
                    Duration = TimeSpan.FromMilliseconds(420),
                    Easing = EaseSoft,
                    FillMode = FillMode.Both,
                    Children =
                    {
                        new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, 0.24) } },
                        new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, 0.0) } }
                    }
                };

                await Task.WhenAll(
                    foldDown.RunAsync(CalendarFlipSheet, ct),
                    unshade.RunAsync(CalendarFlipShade, ct));

                if (!ct.IsCancellationRequested)
                {
                    ApplyDateToCard(toDate);
                }
            }

            if (!ct.IsCancellationRequested)
            {
                CalendarFlipSheet.IsVisible = false;
                CalendarFlipShade.Opacity = 0;
            }
        }
        catch (TaskCanceledException)
        {
        }
    }

    private static string BuildWeekCaption(DateTime start)
    {
        var today = DateTime.Today;
        if (today < start)
        {
            var days = Math.Max(1, (int)(start - today).TotalDays);
            return string.Format(Localization.GeneralCaptionDaysBeforeFormat, days);
        }

        var diffDays = (int)(today - MondayOf(start)).TotalDays;
        var week = Math.Max(1, diffDays / 7 + 1);
        return string.Format(Localization.GeneralCaptionWeekFormat, week);
    }

    private void ResetShieldToWhite()
    {
        ShieldBaseOutline.Opacity = 0.9;
        ShieldBaseCheck.Opacity = 0.9;
        ShieldAccentFill.Opacity = 0;
        ShieldAccentOutline.StrokeDashOffset = 36;
        ShieldAccentCheck.StrokeDashOffset = 9;
    }

    private async void UpdateShieldState(bool triggerPaint)
    {
        var enabled = ViewModel?.SettingsService.Settings.IsSentryEnabled == true;
        ShieldBadge.Classes.Set("on", enabled);
        ShieldBadge.Classes.Set("hot", enabled && _isCrashFocused);

        if (!enabled)
        {
            _shieldPaintCts?.Cancel();
            ResetShieldToWhite();
            return;
        }

        if (!triggerPaint)
        {
            return;
        }

        _shieldPaintCts?.Cancel();
        var cts = new CancellationTokenSource();
        _shieldPaintCts = cts;
        var ct = cts.Token;

        ResetShieldToWhite();

        try
        {
            await Task.Delay(220, ct);
            if (ct.IsCancellationRequested || !IsLoaded || ViewModel?.SettingsService.Settings.IsSentryEnabled != true)
            {
                return;
            }

            var drawOutline = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(440),
                Easing = EaseSoft,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Shape.StrokeDashOffsetProperty, 36.0) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Shape.StrokeDashOffsetProperty, 0.0) } }
                }
            };

            var fadeBase = new Animation
            {
                Delay = TimeSpan.FromMilliseconds(180),
                Duration = TimeSpan.FromMilliseconds(260),
                Easing = EaseSoft,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, 0.9) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, 0.0) } }
                }
            };

            var fillSolid = new Animation
            {
                Delay = TimeSpan.FromMilliseconds(260),
                Duration = TimeSpan.FromMilliseconds(320),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, 0.0) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, 1.0) } }
                }
            };

            var drawCheck = new Animation
            {
                Delay = TimeSpan.FromMilliseconds(380),
                Duration = TimeSpan.FromMilliseconds(280),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Shape.StrokeDashOffsetProperty, 9.0) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Shape.StrokeDashOffsetProperty, 0.0) } }
                }
            };

            var shieldPop = new Animation
            {
                Delay = TimeSpan.FromMilliseconds(320),
                Duration = TimeSpan.FromMilliseconds(340),
                Easing = EaseFluent,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0),
                        Setters =
                        {
                            new Setter(ScaleTransform.ScaleXProperty, 1.0),
                            new Setter(ScaleTransform.ScaleYProperty, 1.0)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(0.5),
                        Setters =
                        {
                            new Setter(ScaleTransform.ScaleXProperty, 1.09),
                            new Setter(ScaleTransform.ScaleYProperty, 1.09)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1),
                        Setters =
                        {
                            new Setter(ScaleTransform.ScaleXProperty, 1.0),
                            new Setter(ScaleTransform.ScaleYProperty, 1.0)
                        }
                    }
                }
            };

            await Task.WhenAll(
                drawOutline.RunAsync(ShieldAccentOutline, ct),
                fadeBase.RunAsync(ShieldBaseOutline, ct),
                fadeBase.RunAsync(ShieldBaseCheck, ct),
                fillSolid.RunAsync(ShieldAccentFill, ct),
                drawCheck.RunAsync(ShieldAccentCheck, ct),
                shieldPop.RunAsync(ShieldCanvas, ct));

            if (!ct.IsCancellationRequested)
            {
                ShieldAccentOutline.StrokeDashOffset = 0;
                ShieldAccentCheck.StrokeDashOffset = 0;
                ShieldAccentFill.Opacity = 1.0;
                ShieldBaseOutline.Opacity = 0;
                ShieldBaseCheck.Opacity = 0;
            }
        }
        catch (TaskCanceledException)
        {
        }
    }

    private void QuickDateChip_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: DateTime date } && ViewModel?.SettingsService.Settings is { } settings)
        {
            settings.SingleWeekStartTime = date;
        }
    }

    private void DateSection_OnPointerEntered(object? sender, PointerEventArgs e)
    {
        _isCrashFocused = false;
        UpdateShieldState(triggerPaint: false);
        var selected = (ViewModel?.SettingsService.Settings.SingleWeekStartTime ?? DateTime.Today).Date;
        StepLayout.Caption = BuildWeekCaption(selected);
    }

    private void CrashSection_OnPointerEntered(object? sender, PointerEventArgs e)
    {
        _isCrashFocused = true;
        UpdateShieldState(triggerPaint: false);
        StepLayout.Caption = Localization.GeneralCaptionCrashHint;
    }

    private void Section_OnPointerExited(object? sender, PointerEventArgs e)
    {
        _isCrashFocused = false;
        UpdateShieldState(triggerPaint: false);
        var selected = (ViewModel?.SettingsService.Settings.SingleWeekStartTime ?? DateTime.Today).Date;
        StepLayout.Caption = BuildWeekCaption(selected);
    }

    private async void ButtonPrivacyDetails_OnClick(object? sender, RoutedEventArgs e)
    {
        var welcomeWindow = this.FindAncestorOfType<WelcomeWindow>();
        if (welcomeWindow == null)
        {
            return;
        }

        await welcomeWindow.OpenDocumentSheetAsync(
            Localization.PrivacyPolicyDialogTitle,
            new Uri("avares://ClassIsland/Assets/Documents/Privacy_.md"),
            isMarkdown: true);
    }

    private void ButtonNext_OnClick(object? sender, RoutedEventArgs e)
    {
        WelcomeWindow.WelcomeNavigateForwardCommand.Execute(this);
    }
}
