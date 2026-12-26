using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Models;
using ClassIsland.Services;
using ClassIsland.Shared;

namespace ClassIsland.Controls;

/// <summary>
/// WeatherPackIconControl.xaml 的交互逻辑
/// </summary>
[PseudoClasses(":rainy")]
public partial class WeatherPackIconControl : UserControl, INotifyPropertyChanged
{
    private const string SimpleTextWeatherIconId = "classisland.weatherIcons.simpleText";

    private string _weatherName = "";
    private bool _showWeatherText;
    private bool _showRangeSeparator;
    private Settings? _subscribedSettings;
    
    public static readonly StyledProperty<string> CodeProperty = AvaloniaProperty.Register<WeatherPackIconControl, string>(
        nameof(Code));

    public string Code
    {
        get => GetValue(CodeProperty);
        set => SetValue(CodeProperty, value);
    }

    public static readonly StyledProperty<string> WeatherNameProperty = AvaloniaProperty.Register<WeatherPackIconControl, string>(
        nameof(WeatherName));

    public string WeatherName
    {
        get => GetValue(WeatherNameProperty);
        set => SetValue(WeatherNameProperty, value);
    }

    public static readonly StyledProperty<bool> AllowColorProperty = AvaloniaProperty.Register<WeatherPackIconControl, bool>(
        nameof(AllowColor), true);

    public bool AllowColor
    {
        get => GetValue(AllowColorProperty);
        set => SetValue(AllowColorProperty, value);
    }

    public static readonly StyledProperty<bool> AllowShowTextProperty = AvaloniaProperty.Register<WeatherPackIconControl, bool>(
        nameof(AllowShowText), true);

    public bool AllowShowText
    {
        get => GetValue(AllowShowTextProperty);
        set => SetValue(AllowShowTextProperty, value);
    }

    public static readonly DirectProperty<WeatherPackIconControl, bool> ShowWeatherTextProperty =
        AvaloniaProperty.RegisterDirect<WeatherPackIconControl, bool>(
            nameof(ShowWeatherText),
            o => o.ShowWeatherText);

    public bool ShowWeatherText
    {
        get => _showWeatherText;
        private set => SetAndRaise(ShowWeatherTextProperty, ref _showWeatherText, value);
    }

    public static readonly DirectProperty<WeatherPackIconControl, bool> ShowRangeSeparatorProperty =
        AvaloniaProperty.RegisterDirect<WeatherPackIconControl, bool>(
            nameof(ShowRangeSeparator),
            o => o.ShowRangeSeparator);

    public bool ShowRangeSeparator
    {
        get => _showRangeSeparator;
        private set => SetAndRaise(ShowRangeSeparatorProperty, ref _showRangeSeparator, value);
    }

    private string _weatherColor = "";

    public string WeatherColor
    {
        get => _weatherColor;
        set => SetField(ref _weatherColor, value);
    }

    public IWeatherService? WeatherService => IAppHost.TryGetService<IWeatherService>();

    public WeatherPackIconControl()
    {
        InitializeComponent();
        this.GetObservable(CodeProperty).Subscribe(_ =>
        {
            WeatherName = App.GetService<IWeatherService>().GetWeatherTextByCode(Code);
            if (AllowColor)
            {
                PseudoClasses.Set(":rainy", (WeatherName.Contains('雨') || WeatherName is "飑"));
            }
            else
            {
                PseudoClasses.Set(":rainy", false);
            }
            UpdateTextVisibility();
        });
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_subscribedSettings != null)
        {
            _subscribedSettings.PropertyChanged -= SettingsOnPropertyChanged;
        }

        _subscribedSettings = IAppHost.TryGetService<SettingsService>()?.Settings;
        if (_subscribedSettings != null)
        {
            _subscribedSettings.PropertyChanged += SettingsOnPropertyChanged;
        }

        UpdateTextVisibility();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_subscribedSettings != null)
        {
            _subscribedSettings.PropertyChanged -= SettingsOnPropertyChanged;
            _subscribedSettings = null;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AllowShowTextProperty ||
            change.Property == TagProperty ||
            change.Property == WeatherNameProperty)
        {
            UpdateTextVisibility();
        }
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(Settings.ShowWeatherTextWithIcon) or nameof(Settings.WeatherIconId)))
        {
            return;
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            UpdateTextVisibility();
        }
        else
        {
            Dispatcher.UIThread.Post(UpdateTextVisibility);
        }
    }

    private void UpdateTextVisibility()
    {
        var settings = _subscribedSettings ?? IAppHost.TryGetService<SettingsService>()?.Settings;
        var showText = AllowShowText
                       && settings is { ShowWeatherTextWithIcon: true }
                       && settings.WeatherIconId != SimpleTextWeatherIconId
                       && !string.IsNullOrWhiteSpace(WeatherName);
        ShowWeatherText = showText;
        ShowRangeSeparator = showText && string.Equals(Tag?.ToString(), "To", StringComparison.Ordinal);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
