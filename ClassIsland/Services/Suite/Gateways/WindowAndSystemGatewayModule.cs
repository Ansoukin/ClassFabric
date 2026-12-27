using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Services.Management;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Suite.Protocol;
using ClassIsland.Suite.Protocol.Models;
using ClassIsland.Suite.Ui;

namespace ClassIsland.Services.Suite.Gateways;

/// <summary>
/// 窗口感知与宿主环境元信息只读能力域（<c>host.window.*</c> / <c>host.system.getAppInfo</c>）。
/// </summary>
public sealed class WindowAndSystemGatewayModule : ISuiteGatewayModule
{
    private readonly WindowZOrderCoordinator _zOrderCoordinator;
    private readonly IManagementService _managementService;
    private readonly SettingsService _settingsService;

    public WindowAndSystemGatewayModule(
        WindowZOrderCoordinator zOrderCoordinator,
        IManagementService managementService,
        SettingsService settingsService)
    {
        _zOrderCoordinator = zOrderCoordinator;
        _managementService = managementService;
        _settingsService = settingsService;
    }

    public IEnumerable<SuiteGatewayRoute> GetRoutes()
    {
        yield return new SuiteGatewayRoute(
            SuiteMethods.HostWindowGetIslandBounds,
            SuiteGatewayTier.ReadOnly,
            HandleGetIslandBoundsAsync);

        yield return new SuiteGatewayRoute(
            SuiteMethods.HostWindowGetForeground,
            SuiteGatewayTier.ReadOnly,
            HandleGetForegroundWindowAsync);

        yield return new SuiteGatewayRoute(
            SuiteMethods.HostSystemGetAppInfo,
            SuiteGatewayTier.ReadOnly,
            HandleGetAppInfoAsync);
    }

    private ValueTask<JsonElement?> HandleGetIslandBoundsAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var snapshot = _zOrderCoordinator.BuildIslandBoundsSnapshot();
        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(snapshot));
    }

    private ValueTask<JsonElement?> HandleGetForegroundWindowAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        try
        {
            var winSvc = PlatformServices.WindowPlatformService;
            var hwnd = winSvc.ForegroundWindowHandle;
            var snapshot = hwnd == nint.Zero
                ? new SuiteForegroundWindowSnapshot(0, 0, string.Empty, string.Empty, false, false)
                : new SuiteForegroundWindowSnapshot(
                    Hwnd: hwnd.ToInt64(),
                    ProcessId: winSvc.GetWindowPid(hwnd),
                    Title: winSvc.GetWindowTitle(hwnd) ?? string.Empty,
                    ClassName: winSvc.GetWindowClassName(hwnd) ?? string.Empty,
                    IsMaximized: winSvc.IsWindowMaximized(hwnd),
                    IsMinimized: winSvc.IsWindowMinimized(hwnd));

            return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(snapshot));
        }
        catch
        {
            var empty = new SuiteForegroundWindowSnapshot(0, 0, string.Empty, string.Empty, false, false);
            return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(empty));
        }
    }

    private ValueTask<JsonElement?> HandleGetAppInfoAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var snapshot = new SuiteHostAppInfoSnapshot(
            AppVersion: App.AppVersion,
            ProtocolMajor: SuiteProtocolConstants.ProtocolMajor,
            ProtocolMinor: SuiteProtocolConstants.ProtocolMinor,
            HostHasUIAccess: _zOrderCoordinator.HostHasUIAccess,
            IsManagementEnabled: _managementService.IsManagementEnabled,
            IsSafeMode: App.ApplicationCommand.Safe,
            LanguageCode: SuiteUiResources.NormalizeLanguageCode(_settingsService.Settings.LanguageCode),
            AppRootDirectory: CommonDirectories.AppRootFolderPath,
            SupportedFeatures: SuiteProtocolConstants.HostDefaultFeatures);

        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(snapshot));
    }
}
