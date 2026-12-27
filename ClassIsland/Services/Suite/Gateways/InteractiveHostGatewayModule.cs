using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Abstractions.Services.Management;
using ClassIsland.Core.Abstractions.Services.SpeechService;
using ClassIsland.Core.Icons;
using ClassIsland.Core.Models.Notification;
using ClassIsland.Shared.Enums;
using ClassIsland.Suite.Protocol;
using ClassIsland.Suite.Protocol.Models;
using ClassIsland.Suite.Protocol.Rpc;

namespace ClassIsland.Services.Suite.Gateways;

/// <summary>
/// 受控交互宿主能力域（<c>host.notify</c> / <c>host.notification.getState</c> / <c>host.speech.*</c> / <c>host.audio.play</c> / <c>host.uri.navigate</c> / <c>host.auth.verify</c>）。
/// 全部挂接频控与参数安全校验，防止刷屏或越界导航。
/// </summary>
public sealed class InteractiveHostGatewayModule : ISuiteGatewayModule
{
    private static readonly Guid SuiteNotificationProviderGuid = new("2C7F4D81-6A9B-4F0E-8B12-9A5E3C1D7F40");
    private static readonly Guid SuiteNotificationChannelGuid = new("A8E31C54-9D2B-47A1-B6E0-4F2C8D1A3B9E");
    private static readonly HashSet<string> AllowedAudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".wav", ".mp3", ".ogg", ".flac", ".m4a"
    };

    private const int MaxNotifyTitleLength = 120;
    private const int MaxNotifyMessageLength = 400;
    private const int MaxSpeechTextLength = 240;

    private readonly INotificationHostService _notificationHostService;
    private readonly ISpeechService _speechService;
    private readonly IAudioService _audioService;
    private readonly IUriNavigationService _uriNavigationService;
    private readonly IManagementService _managementService;
    private readonly SettingsService _settingsService;

    public InteractiveHostGatewayModule(
        INotificationHostService notificationHostService,
        ISpeechService speechService,
        IAudioService audioService,
        IUriNavigationService uriNavigationService,
        IManagementService managementService,
        SettingsService settingsService)
    {
        _notificationHostService = notificationHostService;
        _speechService = speechService;
        _audioService = audioService;
        _uriNavigationService = uriNavigationService;
        _managementService = managementService;
        _settingsService = settingsService;
    }

    public IEnumerable<SuiteGatewayRoute> GetRoutes()
    {
        yield return new SuiteGatewayRoute(
            SuiteMethods.HostNotificationGetState,
            SuiteGatewayTier.ReadOnly,
            HandleGetNotificationStateAsync);

        yield return new SuiteGatewayRoute(
            SuiteMethods.HostNotify,
            SuiteGatewayTier.ControlledUi,
            HandleNotifyAsync,
            RateLimitPerMinute: 20);

        yield return new SuiteGatewayRoute(
            SuiteMethods.HostSpeechSpeak,
            SuiteGatewayTier.ControlledUi,
            HandleSpeechSpeakAsync,
            RateLimitPerMinute: 30);

        yield return new SuiteGatewayRoute(
            SuiteMethods.HostSpeechClear,
            SuiteGatewayTier.ControlledUi,
            HandleSpeechClearAsync,
            RateLimitPerMinute: 30);

        yield return new SuiteGatewayRoute(
            SuiteMethods.HostAudioPlay,
            SuiteGatewayTier.ControlledUi,
            HandleAudioPlayAsync,
            RateLimitPerMinute: 30);

        yield return new SuiteGatewayRoute(
            SuiteMethods.HostUriNavigate,
            SuiteGatewayTier.ControlledUi,
            HandleUriNavigateAsync,
            RateLimitPerMinute: 30);

        yield return new SuiteGatewayRoute(
            SuiteMethods.HostAuthVerify,
            SuiteGatewayTier.ControlledUi,
            HandleAuthVerifyAsync,
            RateLimitPerMinute: 10);
    }

    private ValueTask<JsonElement?> HandleGetNotificationStateAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var snapshot = new SuiteNotificationStateSnapshot(
            IsNotificationEnabled: _settingsService.Settings.IsNotificationEnabled,
            IsPlaying: _notificationHostService.IsNotificationsPlaying,
            QueuedCount: _notificationHostService.RequestQueue.Count);
        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(snapshot));
    }

    private ValueTask<JsonElement?> HandleNotifyAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var req = SuiteJsonSerializer.Deserialize<SuiteNotifyRequest>(parameters)
            ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "缺少 host.notify 请求参数。");

        if (string.IsNullOrWhiteSpace(req.Title))
        {
            throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "提醒标题不能为空。");
        }

        var title = Truncate(req.Title.Trim(), MaxNotifyTitleLength);
        var message = string.IsNullOrWhiteSpace(req.Message) ? null : Truncate(req.Message.Trim(), MaxNotifyMessageLength);
        var duration = TimeSpan.FromMilliseconds(Math.Clamp(req.DurationMs, 1500, 15000));
        var speech = req.EnableSpeech
            ? Truncate((req.SpeechText ?? message ?? title).Trim(), MaxSpeechTextLength)
            : string.Empty;

        Dispatcher.UIThread.Post(() =>
        {
            var mask = NotificationContent.CreateTwoIconsMask(title, leftIcon: FluentIcons.PlugConnectedRegular, rightIcon: string.Empty,
                factory: c =>
                {
                    if (message is null)
                    {
                        c.Duration = duration;
                        c.SpeechContent = speech;
                    }
                });

            NotificationContent? overlay = message is not null
                ? NotificationContent.CreateSimpleTextContent(message, c =>
                {
                    c.Duration = duration;
                    c.SpeechContent = speech;
                })
                : null;

            var notificationRequest = new NotificationRequest
            {
                MaskContent = mask,
                OverlayContent = overlay
            };

            _notificationHostService.ShowNotification(
                notificationRequest,
                SuiteNotificationProviderGuid,
                SuiteNotificationChannelGuid,
                pushNotifications: true,
                isPlayed: false);
        });

        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(new SuiteNotifyResponse(true)));
    }

    private ValueTask<JsonElement?> HandleSpeechSpeakAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var req = SuiteJsonSerializer.Deserialize<SuiteSpeechSpeakRequest>(parameters)
            ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "缺少 host.speech.speak 请求参数。");

        if (string.IsNullOrWhiteSpace(req.Text))
        {
            throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "朗读文本不能为空。");
        }

        var sanitized = Truncate(req.Text.Trim(), MaxSpeechTextLength);
        if (req.ClearQueueFirst)
        {
            _speechService.ClearSpeechQueue();
        }

        _speechService.EnqueueSpeechQueue(sanitized);
        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(new SuiteSpeechSpeakResponse(true)));
    }

    private ValueTask<JsonElement?> HandleSpeechClearAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        _speechService.ClearSpeechQueue();
        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(new SuiteSpeechSpeakResponse(true)));
    }

    private ValueTask<JsonElement?> HandleAudioPlayAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var req = SuiteJsonSerializer.Deserialize<SuiteAudioPlayRequest>(parameters)
            ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "缺少 host.audio.play 请求参数。");

        if (string.IsNullOrWhiteSpace(req.FilePath))
        {
            throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "音频文件路径不能为空。");
        }

        var fullPath = Path.GetFullPath(req.FilePath.Trim());
        var ext = Path.GetExtension(fullPath);
        if (!AllowedAudioExtensions.Contains(ext) || !File.Exists(fullPath))
        {
            return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(
                new SuiteAudioPlayResponse(false, "音频文件不存在或格式不受支持。")));
        }

        var volume = Math.Clamp(req.Volume, 0f, 1f);
        // 异步播放避免阻塞 RPC 响应，并在后台 MTA 线程调用音频引擎。
        _ = Task.Run(async () =>
        {
            try
            {
                await _audioService.PlayAudioAsync(fullPath, volume).ConfigureAwait(false);
            }
            catch
            {
                // 音频设备不可用时静默降级，不影响主总线。
            }
        });

        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(new SuiteAudioPlayResponse(true)));
    }

    private async ValueTask<JsonElement?> HandleUriNavigateAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var req = SuiteJsonSerializer.Deserialize<SuiteUriNavigateRequest>(parameters)
            ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "缺少 host.uri.navigate 请求参数。");

        if (!Uri.TryCreate(req.Uri, UriKind.Absolute, out var uri))
        {
            throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "URI 格式无效。");
        }

        // 白名单约束：仅允许 classisland://app 与 classisland://plugins 内部导航，禁止经总线任意拉起外部 URL。
        if (!string.Equals(uri.Scheme, IUriNavigationService.UriScheme, StringComparison.OrdinalIgnoreCase) ||
            (!string.Equals(uri.Host, IUriNavigationService.UriDomainApp, StringComparison.OrdinalIgnoreCase) &&
             !string.Equals(uri.Host, IUriNavigationService.UriDomainPlugins, StringComparison.OrdinalIgnoreCase)))
        {
            throw new SuiteRpcException(
                SuiteErrorCodes.UnauthorizedPeer,
                $"禁止通过总线导航非受信任目标 '{uri.Scheme}://{uri.Host}'。");
        }

        Exception? navEx = null;
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            _uriNavigationService.NavigateWrapped(uri, out navEx);
        });

        var result = navEx is null
            ? new SuiteUriNavigateResponse(true)
            : new SuiteUriNavigateResponse(false, navEx.Message);
        return SuiteJsonSerializer.SerializeToElement(result);
    }

    private async ValueTask<JsonElement?> HandleAuthVerifyAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var req = SuiteJsonSerializer.Deserialize<SuiteAuthVerifyRequest>(parameters)
            ?? new SuiteAuthVerifyRequest();

        var level = req.Level?.ToLowerInvariant() switch
        {
            "admin" => AuthorizeLevel.Admin,
            "none" => AuthorizeLevel.None,
            _ => AuthorizeLevel.User
        };

        var cred = _managementService.CredentialConfig;
        var configured = !string.IsNullOrWhiteSpace(cred.AdminCredential) ||
                         !string.IsNullOrWhiteSpace(cred.UserCredential);

        var authorized = await Dispatcher.UIThread.InvokeAsync(() => _managementService.AuthorizeByLevel(level));
        return SuiteJsonSerializer.SerializeToElement(new SuiteAuthVerifyResponse(authorized, configured));
    }

    private static string Truncate(string input, int maxLength) =>
        input.Length <= maxLength ? input : input[..maxLength];
}
