using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using ClassIsland.Assets.Localization.Windows.Welcome;
using ClassIsland.ViewModels;

namespace ClassIsland.Views.WelcomePages;

public partial class AppearancePage : UserControl, IWelcomePage
{
    public WelcomeViewModel ViewModel { get; set; } = null!;

    private readonly DispatcherTimer _annotationTimer;

    public AppearancePage()
    {
        InitializeComponent();
        _annotationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1100) };
        _annotationTimer.Tick += (_, _) => HideAnnotation();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        PreviewClockText.Text = DateTime.Now.ToString("HH:mm");
        if (ViewModel?.SettingsService.Settings is { } settings)
        {
            settings.PropertyChanged -= SettingsOnPropertyChanged;
            settings.PropertyChanged += SettingsOnPropertyChanged;
            UpdatePreview();
        }
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        _annotationTimer.Stop();
        if (ViewModel?.SettingsService.Settings is { } settings)
        {
            settings.PropertyChanged -= SettingsOnPropertyChanged;
        }
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Models.Settings.Scale))
        {
            UpdatePreview();
            ShowAnnotation("scale");
        }
        else if (e.PropertyName == nameof(Models.Settings.Opacity))
        {
            UpdatePreview();
            ShowAnnotation("opacity");
        }
        else if (e.PropertyName == nameof(Models.Settings.RadiusX))
        {
            UpdatePreview();
            ShowAnnotation("radius");
        }
    }

    private void UpdatePreview()
    {
        if (ViewModel?.SettingsService.Settings is not { } settings)
        {
            return;
        }

        var normalizedScale = 0.72 + Math.Clamp((settings.Scale - 0.75) / 1.75, 0, 1) * 0.48;
        PreviewIslandContainer.RenderTransform = new ScaleTransform(normalizedScale, normalizedScale);

        var clampedOpacity = Math.Clamp(settings.Opacity, 0.06, 1.0);
        var clampedRadius = Math.Clamp(settings.RadiusX, 0, 16);
        PreviewIslandBackdrop.Opacity = clampedOpacity;
        PreviewIslandBackdrop.CornerRadius = new CornerRadius(clampedRadius);

        var arcSize = clampedRadius + 10;
        RadiusHighlightArc.Width = arcSize;
        RadiusHighlightArc.Height = arcSize;
        RadiusHighlightArc.CornerRadius = new CornerRadius(clampedRadius, 0, 0, 0);
        ScaleRulerBar.Width = Math.Clamp(182 * normalizedScale, 114, 248);
        var annotationTop = Math.Clamp(16 + 32 * normalizedScale + 10, 52, 92);
        ScreenAnnotation.Margin = new Thickness(0, annotationTop, 0, 0);

        ScaleValueText.Text = $"{settings.Scale:F2}×";
        OpacityValueText.Text = $"{Math.Round(settings.Opacity * 100):F0}%";
        RadiusValueText.Text = $"{settings.RadiusX:F1} px";
    }

    private void ShowAnnotation(string kind)
    {
        if (ViewModel?.SettingsService.Settings is not { } settings)
        {
            return;
        }

        var scalePercent = (int)Math.Round(settings.Scale * 100);
        ScaleRulerBar.IsVisible = kind == "scale";
        OpacityStripeBand.Classes.Set("highlight", kind == "opacity");
        RadiusHighlightArc.Classes.Set("visible", kind == "radius");

        AnnotationLabel.Text = kind switch
        {
            "scale" => $"{settings.Scale:F2}× · {scalePercent}%",
            "opacity" => $"{Math.Round(settings.Opacity * 100):F0}%",
            "radius" => $"{settings.RadiusX:F1} px",
            _ => ""
        };

        ScreenAnnotation.Classes.Add("visible");

        _annotationTimer.Stop();
        _annotationTimer.Start();
    }

    private void HideAnnotation()
    {
        _annotationTimer.Stop();
        ScreenAnnotation.Classes.Remove("visible");
        OpacityStripeBand.Classes.Remove("highlight");
        RadiusHighlightArc.Classes.Remove("visible");
    }

    private void ScaleBlock_OnPointerEntered(object? sender, PointerEventArgs e)
    {
        ShowAnnotation("scale");
    }

    private void OpacityBlock_OnPointerEntered(object? sender, PointerEventArgs e)
    {
        StepLayout.Caption = Localization.AppearanceCaptionOpacity;
        ShowAnnotation("opacity");
    }

    private void RadiusBlock_OnPointerEntered(object? sender, PointerEventArgs e)
    {
        StepLayout.Caption = Localization.AppearanceCaptionRadius;
        ShowAnnotation("radius");
    }

    private void SliderBlock_OnPointerExited(object? sender, PointerEventArgs e)
    {
        StepLayout.Caption = "";
    }

    private void ButtonReset_OnClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.SettingsService.Settings is not { } settings)
        {
            return;
        }

        settings.Scale = 1.0;
        settings.Opacity = 0.5;
        settings.RadiusX = 8.0;
        HideAnnotation();
        UpdatePreview();
    }
}
