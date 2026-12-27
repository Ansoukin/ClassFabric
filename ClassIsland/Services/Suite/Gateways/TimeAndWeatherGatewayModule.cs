using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Suite.Protocol;
using ClassIsland.Suite.Protocol.Models;
using ClassIsland.Suite.Ui;

namespace ClassIsland.Services.Suite.Gateways;

/// <summary>
/// 精准校时、天气与外观快照只读能力域（<c>host.time.*</c> / <c>host.weather.*</c> / <c>host.appearance.*</c>）。
/// </summary>
public sealed class TimeAndWeatherGatewayModule : ISuiteGatewayModule
{
    private readonly IExactTimeService _exactTimeService;
    private readonly IWeatherService _weatherService;
    private readonly IThemeService _themeService;
    private readonly SettingsService _settingsService;

    public TimeAndWeatherGatewayModule(
        IExactTimeService exactTimeService,
        IWeatherService weatherService,
        IThemeService themeService,
        SettingsService settingsService)
    {
        _exactTimeService = exactTimeService;
        _weatherService = weatherService;
        _themeService = themeService;
        _settingsService = settingsService;
    }

    public IEnumerable<SuiteGatewayRoute> GetRoutes()
    {
        yield return new SuiteGatewayRoute(
            SuiteMethods.HostTimeGet,
            SuiteGatewayTier.ReadOnly,
            HandleGetTimeAsync);

        yield return new SuiteGatewayRoute(
            SuiteMethods.HostWeatherGetCurrent,
            SuiteGatewayTier.ReadOnly,
            HandleGetWeatherAsync);

        yield return new SuiteGatewayRoute(
            SuiteMethods.HostWeatherGetForecast,
            SuiteGatewayTier.ReadOnly,
            HandleGetWeatherForecastAsync);

        yield return new SuiteGatewayRoute(
            SuiteMethods.HostAppearanceGet,
            SuiteGatewayTier.ReadOnly,
            HandleGetAppearanceAsync);
    }

    public SuiteAppearanceSnapshot BuildAppearanceSnapshot()
    {
        var settings = _settingsService.Settings;
        var accent = settings.PrimaryColor;
        var accentArgb = ((uint)accent.A << 24) | ((uint)accent.R << 16) | ((uint)accent.G << 8) | accent.B;

        return new SuiteAppearanceSnapshot(
            ThemeMode: settings.Theme,
            EffectiveIsDark: _themeService.CurrentRealThemeMode == 1,
            AccentColorArgb: accentArgb,
            LanguageCode: SuiteUiResources.NormalizeLanguageCode(settings.LanguageCode));
    }

    private ValueTask<JsonElement?> HandleGetTimeAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var localNow = _exactTimeService.GetCurrentLocalDateTime();
        var localOffset = new DateTimeOffset(localNow, TimeZoneInfo.Local.GetUtcOffset(localNow));
        var settings = _settingsService.Settings;

        var snapshot = new SuiteExactTimeSnapshot(
            LocalTime: localOffset,
            UtcTime: localOffset.ToUniversalTime(),
            TimeOffsetSeconds: settings.TimeOffsetSeconds,
            DebugTimeOffsetSeconds: settings.DebugTimeOffsetSeconds,
            SyncStatusMessage: _exactTimeService.SyncStatusMessage ?? string.Empty);

        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(snapshot));
    }

    private ValueTask<JsonElement?> HandleGetWeatherAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var settings = _settingsService.Settings;
        var info = settings.LastWeatherInfo;
        var weatherCode = info.Current.Weather ?? "99";
        var weatherText = _weatherService.GetWeatherTextByCode(weatherCode);

        DateTimeOffset? updatedAt = info.UpdateTimeUnix > 0
            ? DateTimeOffset.FromUnixTimeMilliseconds(info.UpdateTimeUnix).ToLocalTime()
            : null;

        var snapshot = new SuiteWeatherSnapshot(
            IsRefreshed: _weatherService.IsWeatherRefreshed,
            CityId: settings.CityId ?? string.Empty,
            CityName: settings.CityName ?? string.Empty,
            WeatherCode: weatherCode,
            WeatherText: weatherText,
            TemperatureValue: info.Current.Temperature.Value ?? string.Empty,
            TemperatureUnit: info.Current.Temperature.Unit ?? string.Empty,
            HumidityValue: info.Current.Humidity.Value ?? string.Empty,
            HumidityUnit: info.Current.Humidity.Unit ?? string.Empty,
            UpdatedAtLocal: updatedAt,
            ActiveAlertCount: info.Alerts?.Count ?? 0);

        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(snapshot));
    }

    private ValueTask<JsonElement?> HandleGetWeatherForecastAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var settings = _settingsService.Settings;
        var info = settings.LastWeatherInfo;
        var dailyWeather = info.ForecastDaily.Weather.Value ?? [];
        var dailyTemp = info.ForecastDaily.Temperature.Value ?? [];
        var dailyPrecip = info.ForecastDaily.PrecipitationProbability.Value ?? [];

        var dayCount = Math.Max(dailyWeather.Count, dailyTemp.Count);
        var daily = new List<SuiteWeatherDailyEntry>(dayCount);
        for (var i = 0; i < dayCount; i++)
        {
            var fromCode = i < dailyWeather.Count ? dailyWeather[i].From : "99";
            var toCode = i < dailyWeather.Count ? dailyWeather[i].To : fromCode;
            var tempMin = i < dailyTemp.Count ? dailyTemp[i].To : string.Empty;
            var tempMax = i < dailyTemp.Count ? dailyTemp[i].From : string.Empty;
            var precip = i < dailyPrecip.Count ? dailyPrecip[i] : null;

            daily.Add(new SuiteWeatherDailyEntry(
                DayOffset: i,
                WeatherFromCode: fromCode,
                WeatherFromText: _weatherService.GetWeatherTextByCode(fromCode),
                WeatherToCode: toCode,
                WeatherToText: _weatherService.GetWeatherTextByCode(toCode),
                TempMin: tempMin,
                TempMax: tempMax,
                PrecipitationProbability: precip));
        }

        var alerts = new List<SuiteWeatherAlertInfo>();
        if (info.Alerts is not null)
        {
            foreach (var alert in info.Alerts)
            {
                var pubOffset = new DateTimeOffset(alert.PubTime, TimeZoneInfo.Local.GetUtcOffset(alert.PubTime));
                alerts.Add(new SuiteWeatherAlertInfo(
                    AlertId: alert.AlertId ?? string.Empty,
                    Title: alert.Title ?? string.Empty,
                    Type: alert.Type ?? string.Empty,
                    Level: alert.Level ?? string.Empty,
                    Detail: alert.Detail ?? string.Empty,
                    PublishedAtLocal: pubOffset));
            }
        }

        var snapshot = new SuiteWeatherForecastSnapshot(
            CityId: settings.CityId ?? string.Empty,
            CityName: settings.CityName ?? string.Empty,
            Daily: daily,
            Alerts: alerts);

        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(snapshot));
    }

    private ValueTask<JsonElement?> HandleGetAppearanceAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var snapshot = BuildAppearanceSnapshot();
        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(snapshot));
    }
}
