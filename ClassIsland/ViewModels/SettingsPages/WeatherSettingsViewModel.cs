using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using Avalonia.Threading;
using ClassIsland.Core.Models.Weather;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Platforms.Abstraction.Services;
using ClassIsland.Services;
using ClassIsland.Views.SettingPages;
using Microsoft.Extensions.Logging;

namespace ClassIsland.ViewModels.SettingsPages;

public partial class WeatherSettingsViewModel : ObservableRecipient
{
    private readonly SettingsService _settingsService;
    private readonly ILocationService _locationService;
    private readonly IWeatherService _weatherService;
    private readonly ILogger<WeatherSettingsPage> _logger;
    private readonly DispatcherTimer _searchDebounceTimer;
    private readonly DispatcherTimer _usageRefreshTimer;
    private string _pendingSearchText = string.Empty;
    private bool _isActivated;

    public SettingsService SettingsService => _settingsService;
    public ILocationService LocationService => _locationService;
    public IWeatherService WeatherService => _weatherService;
    public ILogger<WeatherSettingsPage> Logger => _logger;

    [ObservableProperty] private List<City> _citySearchResults = new();
    [ObservableProperty] private bool _isSearchingWeather;
    [ObservableProperty] private bool _isRefreshingWeather;
    [ObservableProperty] private bool _isLocationUpdating;
    [ObservableProperty] private int _selectedLocationSource;
    [ObservableProperty] private int _selectedWeatherProvider;
    [ObservableProperty] private bool _hideLocationPos = true;
    public bool IsLocationPosVisible => !_hideLocationPos;
    partial void OnHideLocationPosChanged(bool value)
    {
        OnPropertyChanged(nameof(IsLocationPosVisible));
    }

    // API 用量限制仅对带 Key 的数据源有意义（小米无额度概念），小米源下整项隐藏。
    public bool IsUsageLimitVisible => SelectedWeatherProvider is 1 or 2;

    // 各源专属设置项的显隐。直接绑定布尔属性而不用转换器比较索引：
    // 嵌套在 SettingsExpander 里的项隐藏时必须自己干净折叠，绑定链少一层转换器就少一个出错环节。
    public bool IsOpenWeatherSelected => SelectedWeatherProvider == 1;
    public bool IsQWeatherSelected => SelectedWeatherProvider == 2;

    // 小米源自身就是回退目标，"失败时回退到小米天气"开关在小米源下没有意义，一并隐藏。
    public bool IsFallbackVisible => SelectedWeatherProvider != 0;

    // 选用“纯文本”图标包时本身就只显示文字，“同时显示天气文字”开关无需再生效。
    public bool IsShowWeatherTextOptionEnabled =>
        _settingsService.Settings.WeatherIconId != "classisland.weatherIcons.simpleText";

    [ObservableProperty] private int _openWeatherDailyUsage;
    [ObservableProperty] private int _qWeatherMonthlyUsage;

    public int OpenWeatherDailyUsageLimit => ClassIsland.Services.WeatherService.OpenWeatherDailyRequestLimit;
    public int QWeatherMonthlyUsageLimit => ClassIsland.Services.WeatherService.QWeatherMonthlyRequestLimit;

    public string OpenWeatherDailyUsageText => BuildUsageText(OpenWeatherDailyUsage, OpenWeatherDailyUsageLimit);
    public string QWeatherMonthlyUsageText => BuildUsageText(QWeatherMonthlyUsage, QWeatherMonthlyUsageLimit);

    public double OpenWeatherDailyUsageRatio => GetUsageRatio(OpenWeatherDailyUsage, OpenWeatherDailyUsageLimit);
    public double QWeatherMonthlyUsageRatio => GetUsageRatio(QWeatherMonthlyUsage, QWeatherMonthlyUsageLimit);

    // 用量到 80% 就提示警示，避免用户在额度耗尽后才后知后觉。
    public bool IsOpenWeatherDailyNearLimit =>
        OpenWeatherDailyUsageLimit > 0 && OpenWeatherDailyUsage >= OpenWeatherDailyUsageLimit * 0.8;
    public bool IsQWeatherMonthlyNearLimit =>
        QWeatherMonthlyUsageLimit > 0 && QWeatherMonthlyUsage >= QWeatherMonthlyUsageLimit * 0.8;

    partial void OnOpenWeatherDailyUsageChanged(int value)
    {
        OnPropertyChanged(nameof(OpenWeatherDailyUsageText));
        OnPropertyChanged(nameof(OpenWeatherDailyUsageRatio));
        OnPropertyChanged(nameof(IsOpenWeatherDailyNearLimit));
    }

    partial void OnQWeatherMonthlyUsageChanged(int value)
    {
        OnPropertyChanged(nameof(QWeatherMonthlyUsageText));
        OnPropertyChanged(nameof(QWeatherMonthlyUsageRatio));
        OnPropertyChanged(nameof(IsQWeatherMonthlyNearLimit));
    }

    private static string BuildUsageText(int used, int limit)
    {
        var percent = limit > 0 ? Math.Min(used * 100 / limit, 100) : 0;
        return $"{used:N0} / {limit:N0} · {percent}%";
    }

    private static double GetUsageRatio(int used, int limit)
    {
        return limit > 0 ? Math.Min((double)used / limit, 1.0) : 0;
    }

    /// <summary>
    /// 刷新用量面板数据。请求计数直接改字典不触发 PropertyChanged，
    /// 页面打开期间只能靠定时轮询同步，页面隐藏后停止轮询省开销。
    /// </summary>
    private void RefreshUsage()
    {
        if (_weatherService is not ClassIsland.Services.WeatherService weatherService)
        {
            return;
        }

        var now = DateTime.Now;
        OpenWeatherDailyUsage = weatherService.GetUsageCount("openweather", $"{now:yyyy-MM-dd}");
        QWeatherMonthlyUsage = weatherService.GetUsageCount("qweather", $"{now:yyyy-MM}");
    }


    public WeatherSettingsViewModel(
        SettingsService settingsService,
        ILocationService locationService,
        IWeatherService weatherService,
        ILogger<WeatherSettingsPage> logger)
    {
        _settingsService = settingsService;
        _locationService = locationService;
        _weatherService = weatherService;
        _logger = logger;

        _searchDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _searchDebounceTimer.Tick += SearchDebounceTimer_Tick;

        _usageRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _usageRefreshTimer.Tick += (_, _) => RefreshUsage();

        SelectedLocationSource = settingsService.Settings.WeatherLocationSource;
        SelectedWeatherProvider = settingsService.Settings.WeatherProvider switch
        {
            "openweather" => 1,
            "qweather" => 2,
            _ => 0
        };
    }

    /// <summary>
    /// 订阅全局设置变更并启动搜索防抖计时。页面加载时调用。
    /// </summary>
    public void Activate()
    {
        if (_isActivated)
        {
            return;
        }

        _isActivated = true;
        _settingsService.Settings.PropertyChanged += SettingsOnPropertyChanged;
        OnPropertyChanged(nameof(IsShowWeatherTextOptionEnabled));
        RefreshUsage();
        _usageRefreshTimer.Start();
    }

    /// <summary>
    /// 释放对全局设置对象的订阅，避免 ViewModel 被静态服务长期保留。页面卸载时调用。
    /// </summary>
    public void Deactivate()
    {
        if (!_isActivated)
        {
            return;
        }

        _isActivated = false;
        _searchDebounceTimer.Stop();
        _usageRefreshTimer.Stop();
        _settingsService.Settings.PropertyChanged -= SettingsOnPropertyChanged;
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsService.Settings.WeatherLocationSource))
        {
            SelectedLocationSource = _settingsService.Settings.WeatherLocationSource;
        }
        else if (e.PropertyName == nameof(SettingsService.Settings.WeatherProvider))
        {
            SelectedWeatherProvider = _settingsService.Settings.WeatherProvider switch
            {
                "openweather" => 1,
                "qweather" => 2,
                _ => 0
            };
        }
        else if (e.PropertyName == nameof(SettingsService.Settings.WeatherIconId))
        {
            OnPropertyChanged(nameof(IsShowWeatherTextOptionEnabled));
        }
    }

    public async Task InitializeAsync()
    {
        try
        {
            CitySearchResults = await _weatherService.GetCitiesByName(string.Empty);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "初始化搜索失败");
        }
    }

    public void OnSearchTextChanged(string? searchText)
    {
        _pendingSearchText = searchText ?? string.Empty;
        _searchDebounceTimer.Stop();
        _searchDebounceTimer.Start();
    }

    private async void SearchDebounceTimer_Tick(object? sender, EventArgs e)
    {
        _searchDebounceTimer.Stop();
        IsSearchingWeather = true;
        try
        {
            CitySearchResults = await _weatherService.GetCitiesByName(_pendingSearchText);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "搜索城市失败");
        }
        finally
        {
            IsSearchingWeather = false;
        }
    }

    [RelayCommand]
    private async Task RefreshWeatherAsync()
    {
        IsRefreshingWeather = true;
        try
        {
            await _weatherService.QueryWeatherAsync();
        }
        finally
        {
            IsRefreshingWeather = false;
        }
    }

    public async Task<WeatherQueryResult> RefreshWeatherWithResultAsync()
    {
        IsRefreshingWeather = true;
        try
        {
            return await _weatherService.QueryWeatherWithResultAsync();
        }
        finally
        {
            IsRefreshingWeather = false;
        }
    }

    public async Task SelectCityAsync(City? city)
    {
        if (city == null) return;
        _settingsService.Settings.CityName = city.Name;
        await RefreshWeatherAsync();
    }

    [RelayCommand]
    public async Task GetCurrentPositionAsync()
    {
        IsLocationUpdating = true;
        try
        {
            var pos = await _locationService.GetLocationAsync();
            _settingsService.Settings.WeatherLongitude = Math.Round(pos.Longitude, 4);
            _settingsService.Settings.WeatherLatitude = Math.Round(pos.Latitude, 4);
            await RefreshWeatherAsync();
        }
        finally
        {
            IsLocationUpdating = false;
        }
    }

    public void ShowLocationCoordinates()
    {
        HideLocationPos = false;
    }

    partial void OnSelectedLocationSourceChanged(int value)
    {
        if (value is not (0 or 1) ||
            value == _settingsService.Settings.WeatherLocationSource)
        {
            return;
        }
        _settingsService.Settings.WeatherLocationSource = value;
        if (value == 1)
        {
            _ = RefreshWeatherAsync();
        }
    }

    partial void OnSelectedWeatherProviderChanged(int value)
    {
        OnPropertyChanged(nameof(IsUsageLimitVisible));
        OnPropertyChanged(nameof(IsOpenWeatherSelected));
        OnPropertyChanged(nameof(IsQWeatherSelected));
        OnPropertyChanged(nameof(IsFallbackVisible));
        if (value is not (0 or 1 or 2))
        {
            return;
        }

        var provider = value switch
        {
            1 => "openweather",
            2 => "qweather",
            _ => "xiaomi"
        };
        if (_settingsService.Settings.WeatherProvider == provider)
        {
            return;
        }

        _settingsService.Settings.WeatherProvider = provider;
        _ = RefreshWeatherAsync();
    }
}
