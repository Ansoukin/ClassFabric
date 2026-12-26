using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform;
using ClassIsland.Core.Extensions;
using Avalonia.Threading;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Helpers;
using ClassIsland.Core.Helpers.Native;
using ClassIsland.Core.Models;
using ClassIsland.Core.Models.Updating;
using ClassIsland.Enums.AppUpdating;
using ClassIsland.Helpers;
using ClassIsland.Models;
using ClassIsland.Models.AppUpdating;
using ClassIsland.Models.Update;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Services.AppUpdating.Sources;
using ClassIsland.Shared;
using ClassIsland.Shared.Enums;
using ClassIsland.Shared.Helpers;
using ClassIsland.Views;
using Downloader;
using DynamicData;
using ICSharpCode.SharpZipLib.GZip;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PhainonDistributionCenter.Shared.Helpers;
using PhainonDistributionCenter.Shared.Models.Client;
using PhainonDistributionCenter.Shared.Models.FileMap;
using Sentry;
using Tmds.DBus.Protocol;
using DownloadProgressChangedEventArgs = Downloader.DownloadProgressChangedEventArgs;
using File = System.IO.File;
using ClassIsland.Assets.Localization.Services.Update;

namespace ClassIsland.Services.AppUpdating;

public class UpdateService : IHostedService, INotifyPropertyChanged
{
    private UpdateWorkingStatus _currentWorkingStatus = UpdateWorkingStatus.Idle;
    public IDownload? Downloader;
    private bool _isCanceled = false;
    private Exception? _networkErrorException;
    private TimeSpan _downloadEtcSeconds = TimeSpan.Zero;
    private DistributionInfoClient _distributionInfo;
    private DistributionMetadata _distributionMetadata;
    private string _currentWorkingMessage = "";

    private const string PhainonRootUrl = "https://distribution.classisland.tech";

    private const string PendingUpdateFileName = "PendingUpdate.json";
    private const string SinglePackageDirectoryName = "Package";

    private GitHubUpdateSource? _gitHubUpdateSource;
    private string? _gitHubUpdateSourceRepository;

    private GitCodeUpdateSource? _gitCodeUpdateSource;

    internal static string UpdateCachePath { get; } = Path.Combine(CommonDirectories.AppCacheFolderPath, "Update");

    public static string UpdateTempPath => Path.Combine(CommonDirectories.AppTempFolderPath, "Updating");

    private static string UpdateDistributionInfoPath { get; } = Path.Combine(UpdateCachePath, "DistributionInfo.json");
    private static string UpdateDistributionMetadataPath { get; } = Path.Combine(UpdateCachePath, "DistributionMetadata.json");

    private static string PendingUpdatePath => Path.Combine(UpdateCachePath, PendingUpdateFileName);
    
    public static readonly string[] AllowedPackageTypes = ["folder", "folderClassic", "installer"];

    // 等待在途下载任务收敛的超时上限。下载器的 BlockTimeout 长达 60s，不设上限会让「停止下载」按钮长时间挂起。
    private static readonly TimeSpan StopDownloadingWaitTimeout = TimeSpan.FromSeconds(5);

    // 静默更新传入 Inno Setup 的参数：全程隐藏窗口、不弹提示框、自动关闭占用并在更新后按原用户拉起新版。
    private const string SilentInstallerArguments =
        "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /CLOSEAPPLICATIONS /LAUNCHAFTERUPDATE";
    private static readonly TimeSpan WaitLessonsReadyTimeout = TimeSpan.FromSeconds(15);

    // 删除下载临时目录的重试参数。Windows 上文件句柄的释放不是瞬时的。
    private const int RemoveTempDirectoryRetryCount = 3;
    private static readonly TimeSpan RemoveTempDirectoryRetryDelay = TimeSpan.FromMilliseconds(200);

    private CancellationTokenSource? _downloadCancellationTokenSource;
    private Task? _downloadTask;
    private int _downloadedCount = 0;
    private int _downloadingCountTotal = 0;
    private bool _isDownloadingProgressIndeterminate = false;
    private Exception? _deployErrorException;
    private bool _isInstallBlockedDuringClass;
    private bool _hasDeferredAutoInstall;
    private int _deferredInstallInProgress;
    private ILessonsService? _lessonsService;
    private readonly TaskCompletionSource _lessonsStateReadyTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ObservableCollection<DownloadTaskInfo> DownloadTasks { get; } = [];

    public DistributionInfoClient DistributionInfo
    {
        get => _distributionInfo;
        set => SetField(ref _distributionInfo, value);
    }

    public DistributionMetadata DistributionMetadata
    {
        get => _distributionMetadata;
        set => SetField(ref _distributionMetadata, value);
    }

    public UpdateWorkingStatus CurrentWorkingStatus
    {
        get => _currentWorkingStatus;
        set => SetField(ref _currentWorkingStatus, value);
    }

    private SettingsService SettingsService
    {
        get;
    }

    public string CurrentWorkingMessage
    {
        get => _currentWorkingMessage;
        set => SetField(ref _currentWorkingMessage, value);
    }

    public bool IsDownloadingProgressIndeterminate
    {
        get => _isDownloadingProgressIndeterminate;
        set => SetField(ref _isDownloadingProgressIndeterminate, value);
    }

    private Settings Settings => SettingsService.Settings;

    private ITaskBarIconService TaskBarIconService
    {
        get;
    }

    private ISplashService SplashService { get; }

    private ILogger<UpdateService> Logger { get; }

    private string MetadataPublisherPublicKey { get; }

    public event EventHandler? UpdateInfoUpdated;
    
    private WebRequestHelper RequestHelper { get; }

    public int DownloadingCountTotal
    {
        get => _downloadingCountTotal;
        set
        {
            if (value == _downloadingCountTotal) return;
            _downloadingCountTotal = value;
            OnPropertyChanged();
        }
    }

    public int DownloadedCount
    {
        get => _downloadedCount;
        set
        {
            if (value == _downloadedCount) return;
            _downloadedCount = value;
            OnPropertyChanged();
        }
    }

    public UpdateService(SettingsService settingsService, ITaskBarIconService taskBarIconService, IHostApplicationLifetime lifetime,
        ISplashService splashService, ILogger<UpdateService> logger)
    {
        SettingsService = settingsService;
        TaskBarIconService = taskBarIconService;
        SplashService = splashService;
        Logger = logger;

        MetadataPublisherPublicKey = AssetLoader.ReadAllText(new Uri(
            "avares://ClassIsland/Assets/TrustedPublicKeys/ClassIsland.MetadataPublisher.asc", UriKind.RelativeOrAbsolute));

        RequestHelper = new WebRequestHelper(AppBase.Current.IsDevelopmentBuild 
                                             && !string.IsNullOrWhiteSpace(Settings.DebugPhainonRootUrlOverride) 
                                             && Uri.TryCreate(Settings.DebugPhainonRootUrlOverride, UriKind.Absolute, out var u1)
            ? u1
            : new Uri(PhainonRootUrl), true);
        _distributionInfo = ConfigureFileHelper.LoadConfig<DistributionInfoClient>(UpdateDistributionInfoPath);
        _distributionMetadata = ConfigureFileHelper.LoadConfig<DistributionMetadata>(UpdateDistributionMetadataPath);
    }

    public bool IsCanceled
    {
        get => _isCanceled;
        set => SetField(ref _isCanceled, value);
    }

    public Exception? NetworkErrorException
    {
        get => _networkErrorException;
        set => SetField(ref _networkErrorException, value);
    }

    public Exception? DeployErrorException
    {
        get => _deployErrorException;
        set => SetField(ref _deployErrorException, value);
    }

    /// <summary>
    /// 最近一次安装更新是否因正在上课而被强制暂缓，供设置页展示提示信息。
    /// </summary>
    public bool IsInstallBlockedDuringClass
    {
        get => _isInstallBlockedDuringClass;
        private set => SetField(ref _isInstallBlockedDuringClass, value);
    }

    public void ClearInstallBlockedDuringClass()
    {
        SetInstallBlockedDuringClass(false);
    }

    public bool IsCurrentlyOnClass()
    {
        var lessonsService = _lessonsService ?? IAppHost.TryGetService<ILessonsService>();
        return lessonsService?.CurrentState == TimeState.OnClass;
    }

    private void SetInstallBlockedDuringClass(bool value)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            IsInstallBlockedDuringClass = value;
        }
        else
        {
            Dispatcher.UIThread.Post(() => IsInstallBlockedDuringClass = value);
        }
    }

    public async Task<bool> AppStartup()
    {
        _ = AppStartupBackground();
        return false;
    }

    private async Task AppStartupBackground()
    {
        if (AllowedPackageTypes.Contains(AppBase.Current.PackagingType))
        {
            CleanupPrevDeployments();
        }

        if (Settings.LastUpdateStatus == UpdateStatus.UpdateDeployed)
        {
            await PlatformServices.DesktopToastService.ShowToastAsync(Localization.UpdateSuccessTitle,
                string.Format(Localization.UpdateSuccessBodyFmt, AppBase.AppVersion), UpdateNotificationClickedCallback);
            Settings.LastUpdateStatus = UpdateStatus.UpToDate;
        }
        
        if (Settings.UpdateMode < 1)
        {
            return;
        }
        
        await CheckUpdateAsync();

        if (Settings.UpdateMode < 2)
        {
            return;
        }

        if (Settings.LastUpdateStatus == UpdateStatus.UpdateAvailable)
        {
            await DownloadUpdateAsync();
        }

        if (Settings.UpdateMode < 3)
        {
            return;
        }

        if (Settings.LastUpdateStatus == UpdateStatus.UpdateDownloaded)
        {
            await WaitForLessonsStateReadyAsync();
            await ExtractUpdateAsync(isAutoUpdate: true);
        }
    }

    public static void RemoveUpdateTemporary(string target)
    {
        if (File.Exists(target))
        {
            NativeWindowHelper.WaitForFile(target);
            File.Delete(target);
        }
        try
        {
            Directory.Delete(UpdateTempPath, true);
        }
        catch (Exception e)
        {
            // ignored
            Console.WriteLine(e);
        }
    }


    public async Task CheckUpdateAsync(bool isForce=false, bool isCancel=false)
    {
        if (!AllowedPackageTypes.Contains(AppBase.Current.PackagingType))
        {
            Logger.LogInformation("当前安装形态 {PackagingType} 不支持应用内自动更新，已跳过更新检查。",
                AppBase.Current.PackagingType);
            Settings.LastUpdateStatus = UpdateStatus.UpToDate;
            NetworkErrorException = new InvalidOperationException(
                Localization.InstallMethodNotSupportedMessage);
            Settings.LastCheckUpdateTime = DateTime.Now;
            UpdateInfoUpdated?.Invoke(this, EventArgs.Empty);
            return;
        }
        var transaction = SentrySdk.StartTransaction("Get Update Info", "appUpdating.getMetadata");
        if (!isCancel)
        {
            NetworkErrorException = null;
            DeployErrorException = null;
            SetInstallBlockedDuringClass(false);
            _hasDeferredAutoInstall = false;
        }
        try
        {
            var spanGetIndex = transaction.StartChild("getIndex");
            var subChannel = GetCurrentSubChannel();
            CurrentWorkingStatus = UpdateWorkingStatus.CheckingUpdates;
            var latest = await FindLatestReleaseAsync(subChannel, isForce);
            PersistUpdateCache(UpdateDistributionMetadataPath, DistributionMetadata);
            var release = latest.Release;
            spanGetIndex.Finish(SpanStatus.Ok);
            if (release == null || !IsNewerVersion(isForce, isCancel, ParseVersionOrThrow(release.Version)))
            {
                Settings.LastUpdateStatus = UpdateStatus.UpToDate;
                transaction.Finish(SpanStatus.Ok);
                return;
            }

            var spanGetDetail = transaction.StartChild("getDetail");
            DistributionInfo = BuildDistributionInfo(release, subChannel);
            PersistUpdateCache(UpdateDistributionInfoPath, DistributionInfo);
            await SavePendingUpdateAsync(latest.Source, release, subChannel);
            Settings.LastUpdateStatus = UpdateStatus.UpdateAvailable;
            await PlatformServices.DesktopToastService.ShowToastAsync(Localization.NewVersionFoundTitle,
                $"{AppBase.AppVersion} -> {release.FriendlyVersion}" + Environment.NewLine +
                Localization.NewVersionFoundFooter, UpdateNotificationClickedCallback);
            spanGetDetail.Finish(SpanStatus.Ok);
            transaction.Finish(SpanStatus.Ok);
        }
        catch (Exception ex)
        {
            Settings.LastUpdateStatus = UpdateStatus.UpToDate;
            NetworkErrorException = ex;
            transaction.GetLastActiveSpan()?.Finish(ex, SpanStatus.InternalError);
            transaction.Finish(ex, SpanStatus.InternalError);
            Logger.LogError(ex, "检查应用更新失败。");
        }
        finally
        {
            Settings.LastCheckUpdateTime = DateTime.Now;
            UpdateInfoUpdated?.Invoke(this, EventArgs.Empty);
            CurrentWorkingStatus = UpdateWorkingStatus.Idle;
        }
    }

    private string GetCurrentSubChannel()
    {
        return AppBase.Current.IsDevelopmentBuild && !string.IsNullOrWhiteSpace(Settings.DebugSubChannelOverride)
            ? Settings.DebugSubChannelOverride
            : AppBase.Current.AppSubChannel;
    }

    private async Task<(IUpdateSource Source, UpdateRelease? Release)> FindLatestReleaseAsync(
        string subChannel, bool isForce)
    {
        var sourceId = UpdateSourceIds.Normalize(Settings.UpdateSourceId);
        if (Settings.UpdateSourceId != sourceId)
        {
            Settings.UpdateSourceId = sourceId;
        }

        var chain = new List<IUpdateSource>();
        switch (sourceId)
        {
            case UpdateSourceIds.PhainonDistributionCenter:
                chain.Add(CreatePhainonUpdateSource());
                break;
            case UpdateSourceIds.GitCode:
                chain.Add(GetGitCodeUpdateSource());
                break;
            default:
                chain.Add(GetGitHubUpdateSource());
                break;
        }

        Exception? primaryError = null;
        foreach (var source in chain)
        {
            try
            {
                var channels = await source.GetChannelsAsync();
                ApplyChannels(source, channels);
                var request = new UpdateSourceRequest(
                    ResolveChannelId(source),
                    subChannel,
                    AppBase.Current.PackagingType,
                    AppBase.AppVersion,
                    isForce);
                var release = await source.GetLatestReleaseAsync(request);
                EnsureReleaseAssetAvailable(source, release, isForce);
                Logger.LogInformation("已使用更新源 {Source} 完成更新检查。", source.DisplayName);
                return (source, release);
            }
            catch (Exception ex)
            {
                primaryError ??= ex;
                Logger.LogWarning(ex, "更新源 {Source} 检查更新失败。", source.DisplayName);
            }
        }

        throw primaryError ?? new InvalidOperationException(Localization.NoAvailableUpdateSourceMessage);
    }

    /// <summary>
    /// 仅当确实需要更新时才要求更新源提供可下载的更新包。若通道上最新版本并不比当前版本新，
    /// 缺少与当前安装形态匹配的更新包不应视为错误，否则已经是最新的用户会看到无谓的报错。
    /// </summary>
    private void EnsureReleaseAssetAvailable(IUpdateSource source, UpdateRelease? release, bool isForce)
    {
        if (source.Kind is not (UpdateSourceKind.GitHub or UpdateSourceKind.GitCode) ||
            release == null ||
            release.Assets.Count > 0 ||
            !IsNewerVersion(isForce, false, ParseVersionOrThrow(release.Version)))
        {
            return;
        }

        throw new InvalidOperationException(
            string.Format(Localization.UpdatePackageMissingOnSourceFmt, source.DisplayName, release.FriendlyVersion));
    }

    private GitHubUpdateSource GetGitHubUpdateSource()
    {
        var repository = string.IsNullOrWhiteSpace(Settings.GitHubUpdateRepository)
            ? UpdateSourceIds.DefaultGitHubRepository
            : Settings.GitHubUpdateRepository.Trim();
        if (_gitHubUpdateSource == null || _gitHubUpdateSourceRepository != repository)
        {
            _gitHubUpdateSource?.Dispose();
            _gitHubUpdateSource = new GitHubUpdateSource(repository, UpdateCachePath, logger: Logger);
            _gitHubUpdateSourceRepository = repository;
        }

        return _gitHubUpdateSource;
    }

    private PhainonUpdateSource CreatePhainonUpdateSource() => new(RequestHelper);

    /// <summary>
    /// 从当前配置的在线更新源拉取历史版本更新日志列表（分发中心源下仍使用 ClassFabric 的 GitHub Releases）。
    /// </summary>
    internal Task<IReadOnlyList<ChangelogVersionInfo>> GetReleaseHistoryAsync(
        bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        var sourceId = UpdateSourceIds.Normalize(Settings.UpdateSourceId);
        var source = sourceId == UpdateSourceIds.GitCode
            ? GetGitCodeUpdateSource()
            : GetGitHubUpdateSource();
        return source.GetReleaseHistoryAsync(forceRefresh, cancellationToken);
    }

    private GitCodeUpdateSource GetGitCodeUpdateSource()
    {
        // GitCode 更新仓库固定，不像 GitHub 那样提供设置覆盖，因此实例只需创建一次。
        _gitCodeUpdateSource ??= new GitCodeUpdateSource(UpdateCachePath, logger: Logger);
        return _gitCodeUpdateSource;
    }

    private void ApplyChannels(IUpdateSource source, UpdateSourceChannels channels)
    {
        var metadata = new DistributionMetadata();
        foreach (var channel in channels.Channels)
        {
            if (Guid.TryParse(channel.Id, out var channelGuid))
            {
                metadata.Channels[channelGuid] = new DistributionMetadata.DistributionChannel
                {
                    Name = channel.Name,
                    Description = channel.Description
                };
            }
            else
            {
                Logger.LogWarning("更新源 {Source} 的通道 {ChannelId} 不是合法的 GUID，已跳过该通道。",
                    source.DisplayName, channel.Id);
            }
        }

        metadata.DefaultChannelId = channels.DefaultChannelId != null &&
                                    Guid.TryParse(channels.DefaultChannelId, out var defaultChannelId) &&
                                    metadata.Channels.ContainsKey(defaultChannelId)
            ? defaultChannelId
            : metadata.Channels.Keys.FirstOrDefault();
        DistributionMetadata = metadata;

        var selected = source is GitHubUpdateSource
            ? GitHubUpdateSource.GetChannelGuid(Settings.GitHubUpdateChannel)
            : Settings.SelectedUpdateChannelV3;
        if (!metadata.Channels.ContainsKey(selected) && metadata.Channels.Count > 0)
        {
            selected = metadata.DefaultChannelId;
        }

        if (Settings.SelectedUpdateChannelV3 != selected)
        {
            Settings.SelectedUpdateChannelV3 = selected;
        }

        if (source is GitHubUpdateSource)
        {
            var channelId = GitHubUpdateSource.GetChannelIdFromGuid(selected);
            if (Settings.GitHubUpdateChannel != channelId)
            {
                Settings.GitHubUpdateChannel = channelId;
            }
        }
    }

    /// <summary>
    /// 仅根据本地信息刷新更新通道列表，不发起阻塞式网络请求。供设置界面在切换更新源后立即刷新通道下拉框。
    /// 分发中心的通道清单由服务端下发，本地只做尽力恢复：上次更新检查若走的就是分发中心，
    /// 缓存里保留的就是它的通道；随后再异步向服务器拉一次最新清单兜底（与官方行为一致）。
    /// </summary>
    internal void RefreshLocalChannelMetadata()
    {
        var sourceId = UpdateSourceIds.Normalize(Settings.UpdateSourceId);
        switch (sourceId)
        {
            case UpdateSourceIds.GitHub:
            {
                var source = GetGitHubUpdateSource();
                ApplyChannels(source, source.CreateChannels());
                break;
            }
            case UpdateSourceIds.GitCode:
            {
                var source = GetGitCodeUpdateSource();
                ApplyChannels(source, source.CreateChannels());
                break;
            }
            case UpdateSourceIds.PhainonDistributionCenter:
                RestoreCachedPhainonChannelMetadata();
                _ = RefreshPhainonChannelMetadataAsync();
                break;
        }
    }

    /// <summary>
    /// 判断通道元数据是否来自分发中心：GitHub/GitCode 通道使用固定的官方 GUID，
    /// 分发中心的通道 GUID 由服务端下发，二者不会重合。
    /// </summary>
    private bool LooksLikePhainonMetadata(DistributionMetadata metadata)
    {
        return metadata.Channels.Count > 0 &&
               metadata.Channels.Keys.All(x => !GitHubUpdateSource.IsGitHubChannelGuid(x));
    }

    private void RestoreCachedPhainonChannelMetadata()
    {
        try
        {
            if (!File.Exists(UpdateDistributionMetadataPath))
            {
                return;
            }
            var cached = ConfigureFileHelper.LoadConfig<DistributionMetadata>(UpdateDistributionMetadataPath);
            if (!LooksLikePhainonMetadata(cached))
            {
                return;
            }

            DistributionMetadata = cached;
            if (cached.Channels.TryGetValue(cached.DefaultChannelId, out _) &&
                !cached.Channels.ContainsKey(Settings.SelectedUpdateChannelV3))
            {
                Settings.SelectedUpdateChannelV3 = cached.DefaultChannelId;
            }
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "恢复分发中心通道缓存失败。");
        }
    }

    /// <summary>
    /// 向分发中心拉取最新通道清单，通道名称与说明均以服务端下发为准。
    /// 拉取期间用户可能已切走更新源，只有当前源仍是分发中心才应用结果，避免晚到的结果覆盖别的源。
    /// 失败时不改动现有元数据，保持上一次的通道显示，等下次检查更新再恢复。
    /// </summary>
    private async Task RefreshPhainonChannelMetadataAsync()
    {
        try
        {
            var channels = await CreatePhainonUpdateSource().GetChannelsAsync();
            if (UpdateSourceIds.Normalize(Settings.UpdateSourceId) != UpdateSourceIds.PhainonDistributionCenter)
            {
                return;
            }
            ApplyChannels(CreatePhainonUpdateSource(), channels);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "从分发中心获取更新通道清单失败。");
        }
    }

    private string ResolveChannelId(IUpdateSource source) => source is GitHubUpdateSource
        ? GitHubUpdateSource.GetChannelIdFromGuid(Settings.SelectedUpdateChannelV3)
        : Settings.SelectedUpdateChannelV3.ToString();

    private static DistributionInfoClient BuildDistributionInfo(UpdateRelease release, string subChannel) =>
        new()
        {
            Version = release.Version,
            FriendlyVersion = release.FriendlyVersion,
            FriendlyVersionShort = release.FriendlyVersion,
            ChangeLog = release.ChangeLog,
            SubChannel = subChannel,
            FileMapJson = release.FileMapJson ?? "",
            FileMapSignature = release.FileMapSignature ?? ""
        };

    private void PersistUpdateCache<T>(string path, T value) where T : class
    {
        try
        {
            ConfigureFileHelper.SaveConfig(path, value);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "保存更新缓存 {} 失败。", path);
        }
    }

    private async Task SavePendingUpdateAsync(IUpdateSource source, UpdateRelease release, string subChannel)
    {
        var asset = release.Assets.FirstOrDefault();
        var descriptor = new PendingUpdateDescriptor(
            source.Kind switch
            {
                UpdateSourceKind.GitHub => UpdateSourceIds.GitHub,
                UpdateSourceKind.GitCode => UpdateSourceIds.GitCode,
                _ => UpdateSourceIds.PhainonDistributionCenter
            },
            release.Version,
            subChannel,
            AppBase.Current.PackagingType,
            asset?.Name,
            asset?.DownloadUri.ToString(),
            asset?.Size ?? 0);
        try
        {
            Directory.CreateDirectory(UpdateCachePath);
            await File.WriteAllTextAsync(PendingUpdatePath, JsonSerializer.Serialize(descriptor));
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "保存待处理更新信息失败。");
        }
    }

    private PendingUpdateDescriptor? LoadPendingUpdate()
    {
        try
        {
            return File.Exists(PendingUpdatePath)
                ? JsonSerializer.Deserialize<PendingUpdateDescriptor>(File.ReadAllText(PendingUpdatePath))
                : null;
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "读取待处理更新信息失败。");
            return null;
        }
    }

    private void ClearPendingUpdate()
    {
        try
        {
            if (File.Exists(PendingUpdatePath))
            {
                File.Delete(PendingUpdatePath);
            }
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "清理待处理更新信息失败。");
        }
    }

    private void UpdateNotificationClickedCallback()
    {
        IAppHost.GetService<IUriNavigationService>().NavigateWrapped(new Uri("classisland://app/settings/update"));
    }

    private static AppVersionNumber CurrentAppVersion =>
        AppVersionNumber.TryParse(AppBase.AppVersion, out var version) ? version : AppVersionNumber.Zero;

    private static AppVersionNumber ParseVersionOrThrow(string version) =>
        AppVersionNumber.TryParse(version, out var parsed)
            ? parsed
            : throw new InvalidOperationException(string.Format(Localization.UnrecognizedVersionFromSourceFmt, version));

    private bool IsNewerVersion(bool isForce, bool isCancel, AppVersionNumber verCode)
    {
        return (verCode > CurrentAppVersion &&
                (Settings.LastUpdateStatus != UpdateStatus.UpdateDownloaded || isCancel)) // 正常更新
               || isForce;
    }

    public async Task DownloadUpdateAsync()
    {
        var downloadTask = DownloadUpdateAsyncCore();
        _downloadTask = downloadTask;
        try
        {
            await downloadTask;
        }
        finally
        {
            if (ReferenceEquals(_downloadTask, downloadTask))
            {
                _downloadTask = null;
            }
        }
    }

    private async Task DownloadUpdateAsyncCore()
    {
        IsDownloadingProgressIndeterminate = true;
        if (!AllowedPackageTypes.Contains(AppBase.Current.PackagingType) || Design.IsDesignMode)
        {
            return;
        }
        var transaction = SentrySdk.StartTransaction("Download Update", "appUpdating.download");
        CleanupDownloadTempDirectory(transaction);

        transaction.StartChild("download");
        if (_downloadCancellationTokenSource != null)
        {
            await _downloadCancellationTokenSource.CancelAsync();
        }

        CancellationTokenSource? cts = null;
        try
        {
            var pendingUpdate = LoadPendingUpdate();
            if (pendingUpdate?.SourceId is UpdateSourceIds.GitHub or UpdateSourceIds.GitCode)
            {
                cts = _downloadCancellationTokenSource = new CancellationTokenSource();
                await DownloadSinglePackageUpdateAsync(pendingUpdate, cts);
                return;
            }

            var fileMap = VerifyAndParseFileMap();
            CurrentWorkingStatus = UpdateWorkingStatus.DownloadingUpdates;
            cts = _downloadCancellationTokenSource = new CancellationTokenSource();
            var cancellationToken = cts.Token;

            var options = new DownloadConfiguration()
            {
                ChunkCount = 4,
                ParallelCount = 4,
                ParallelDownload = true,
                BlockTimeout = 60_000,
                HttpClientTimeout = 60_000
            };
            var (deploymentLock, filesHashed) = await BuildDownloadPlan(fileMap, cancellationToken);

            await DownloadArchivesAsync(filesHashed, options, cancellationToken);
            await WriteDeploymentManifestAsync(deploymentLock, cancellationToken);
            Logger.LogInformation("全部下载完成！");
            Settings.LastUpdateStatus = UpdateStatus.UpdateDownloaded;
        }
        catch (OperationCanceledException)
        {
            transaction.Finish(SpanStatus.Cancelled);
            Logger.LogInformation("已取消下载更新");
        }
        catch (Exception ex)
        {
            NetworkErrorException = ex;
            transaction.Finish(ex, SpanStatus.InternalError);
            Logger.LogError(ex, "下载应用更新失败");
            await RemoveDownloadedFiles(true);
        }
        finally
        {
            if (CurrentWorkingStatus == UpdateWorkingStatus.DownloadingUpdates)
            {
                CurrentWorkingStatus = UpdateWorkingStatus.Idle;
            }
            if (cts != null && ReferenceEquals(_downloadCancellationTokenSource, cts))
            {
                _downloadCancellationTokenSource = null;
            }
        }
    }

    /// <summary>
    /// 清理上一次下载遗留的临时目录。放在独立 span 里上报，失败只记日志不中断本次下载。
    /// </summary>
    private void CleanupDownloadTempDirectory(ISpan transaction)
    {
        var spanDeletePreviousFile = transaction.StartChild("deletePreviousFile");
        try
        {
            if (Directory.Exists(UpdateTempPath))
            {
                Directory.Delete(UpdateTempPath, true);
            }
            spanDeletePreviousFile.Finish(SpanStatus.Ok);
        }
        catch (Exception ex)
        {
            spanDeletePreviousFile.Finish(ex, SpanStatus.InternalError);
            Logger.LogError(ex, "移除下载临时文件失败。");
        }
    }

    /// <summary>校验更新清单签名并反序列化。清单被篡改或损坏时直接抛错，由外层统一处理。</summary>
    private FileMap VerifyAndParseFileMap()
    {
        var publicKey =
            AppBase.Current.IsDevelopmentBuild && !string.IsNullOrWhiteSpace(Settings.DebugPublicKeyOverride)
                ? Settings.DebugPublicKeyOverride
                : MetadataPublisherPublicKey;
        var valid = DetachedSignatureProcessor.VerifyDetachedSignature(DistributionInfo.FileMapJson,
            Encoding.UTF8.GetBytes(DistributionInfo.FileMapSignature), publicKey);
        if (!valid)
        {
            throw new InvalidOperationException(Localization.ManifestSignatureVerificationFailed);
        }

        var fileMap = JsonSerializer.Deserialize<FileMap>(DistributionInfo.FileMapJson);
        if (fileMap == null)
        {
            throw new InvalidOperationException(Localization.ManifestParseFailed);
        }

        return fileMap;
    }

    /// <summary>读取上一个部署留下的文件图与用户变量。文件损坏只降级为全量更新，不阻断下载。</summary>
    private (FileMap PrevFileMap, Dictionary<string, string> PrevUserVars, bool PrevUserVarsLoaded)
        LoadPreviousDeploymentState()
    {
        var prevFileMapPath = Path.Combine(Environment.CurrentDirectory, "files.json");
        var prevFileMapUserVarsPath = Path.Combine(Environment.CurrentDirectory, "files.uvars.json");
        var prevFileMap = new FileMap();
        var prevUserVars = new Dictionary<string, string>();
        var prevFileMapUserVarsLoadSuccess = false;
        if (File.Exists(prevFileMapPath))
        {
            try
            {
                prevFileMap = ConfigureFileHelper.LoadConfigUnWrapped<FileMap>(prevFileMapPath, false);
            }
            catch (Exception e)
            {
                Logger.LogWarning(e, "无法加载当前版本的文件图 {}", prevFileMapPath);
            }
        }
        if (File.Exists(prevFileMapUserVarsPath))
        {
            try
            {
                prevUserVars = ConfigureFileHelper.LoadConfigUnWrapped<Dictionary<string, string>>(prevFileMapUserVarsPath, false);
                prevFileMapUserVarsLoadSuccess = true;
            }
            catch (Exception e)
            {
                Logger.LogWarning(e, "无法加载当前版本的部署用户变量 {}", prevFileMapUserVarsPath);
            }
        }
        return (prevFileMap, prevUserVars, prevFileMapUserVarsLoadSuccess);
    }

    /// <summary>
    /// 计算本次要下载的文件集合：能从上一个部署差量复用的文件跳过（key 是 hash 的 HEX 形式），
    /// 同时登记 Deployment.lock 所需的已存在文件与组件根目录，供部署阶段沿用。
    /// 用户变量加载失败时不展开组件根目录，整个清单按全量更新处理。
    /// </summary>
    private async Task<(DeploymentLock DeploymentLock, Dictionary<string, (string Name, FileMapFile FileInfo)> FilesHashed)>
        BuildDownloadPlan(FileMap fileMap, CancellationToken cancellationToken)
    {
        // key 是 hash（HEX）
        Dictionary<string, (string Name, FileMapFile FileInfo)> filesHashed = [];
        var deploymentLock = new DeploymentLock()
        {
            SubChannel = GetCurrentSubChannel(),
            FileMapSha512 = SHA512.HashData(Encoding.UTF8.GetBytes(DistributionInfo.FileMapJson))
        };

        Logger.LogTrace("正在计算要下载的文件");
        var (prevFileMap, prevUserVars, prevFileMapUserVarsLoadSuccess) = LoadPreviousDeploymentState();
        var vars = ConfigureFileHelper.CopyObject(prevFileMap.Variables);
        if (prevFileMapUserVarsLoadSuccess)
        {
            foreach (var (k, v) in prevUserVars)
            {
                vars[k] = v;
            }
        }

        var root = CommonDirectories.AppPackageRoot;
        foreach (var (id, component) in fileMap.Components)
        {
            var prevComp = prevFileMap.Components.GetValueOrDefault(id);
            var existedFiles = new List<string>();
            deploymentLock.ExistedFiles[id] = existedFiles;

            string? prevCompRoot = null;
            if (prevFileMapUserVarsLoadSuccess)
            {
                prevCompRoot = Path.GetFullPath(Path.Combine(root,
                    VariableStringHelpers.ExpandString(component.Root, vars)));
                if (!PathHelpers.IsSafePath(root, prevCompRoot))
                {
                    throw new InvalidOperationException(Localization.ManifestRootInvalid);
                }
                deploymentLock.ComponentRoots[id] = prevCompRoot;
            }

            foreach (var (path, fileInfo) in component.Files)
            {
                if (prevFileMapUserVarsLoadSuccess && prevCompRoot != null &&
                    Path.Exists(Path.Combine(prevCompRoot, path)) &&
                    component.AllowDiffUpdate &&
                    prevComp?.Files.GetValueOrDefault(path)?.FileSha512.SequenceEqual(fileInfo.FileSha512) == true)
                {
                    await using var file = File.OpenRead(Path.Combine(prevCompRoot, path));
                    var hash = await SHA512.HashDataAsync(file, cancellationToken);
                    if (hash.SequenceEqual(fileInfo.FileSha512))
                    {
                        existedFiles.Add(path);
                        Logger.LogTrace("SKIP {}/{}", id, path);
                        continue;
                    }
                }

                Logger.LogTrace("ADD {}/{}", id, path);
                filesHashed.TryAdd(Convert.ToHexString(fileInfo.FileSha512), (Path.GetFileName(path), fileInfo));
            }
        }

        return (deploymentLock, filesHashed);
    }

    private async Task DownloadArchivesAsync(
        Dictionary<string, (string Name, FileMapFile FileInfo)> filesHashed,
        DownloadConfiguration options, CancellationToken cancellationToken)
    {
        var dlRoot = UpdateTempPath;
        if (!Directory.Exists(dlRoot))
        {
            Directory.CreateDirectory(dlRoot);
        }

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = 8,
            CancellationToken = cancellationToken
        };
        DownloadedCount = 0;
        DownloadingCountTotal = filesHashed.Count;
        IsDownloadingProgressIndeterminate = false;
        Logger.LogInformation("开始下载更新，要下载 {} 个文件", filesHashed.Count);
        var downloadTasksMap = new Dictionary<string, DownloadTaskInfo>();
        DownloadTasks.Clear();
        DownloadTasks.AddRange(filesHashed.Select(x => new DownloadTaskInfo()
        {
            FileName = x.Value.Name,
            Key = x.Key
        }));
        foreach (var info in DownloadTasks)
        {
            downloadTasksMap[info.Key] = info;
        }

        await Parallel.ForEachAsync(filesHashed, parallelOptions, async (pair, token) =>
            await DownloadArchiveAsync(pair, downloadTasksMap, options, dlRoot, token));
    }

    /// <summary>
    /// 下载单个分档压缩包并维护其在下载列表里的状态。进度事件按 250ms 节流，
    /// 避免高频 UI 调度拖慢下载；取消通过注册到 token 的回调转成 TCS 取消。
    /// </summary>
    private async Task DownloadArchiveAsync(
        KeyValuePair<string, (string Name, FileMapFile FileInfo)> pair,
        Dictionary<string, DownloadTaskInfo> downloadTasksMap,
        DownloadConfiguration options, string dlRoot, CancellationToken token)
    {
        var (hashHex, (fileName, file)) = pair;
        var updateStopwatch = Stopwatch.StartNew();
        Logger.LogInformation("开始下载 {}({})", fileName, file.ArchiveDownloadUrl);
        var info = downloadTasksMap.GetValueOrDefault(hashHex) ?? DownloadTaskInfo.CreateEmpty();
        info.State = DownloadState.Downloading;
        await using var downloader = DownloadBuilder.New()
            .WithConfiguration(options)
            .WithUrl(file.ArchiveDownloadUrl)
            .WithFileLocation(Path.Combine(dlRoot, hashHex[..2], hashHex))
            .Build();
        var taskCompletionSource = new TaskCompletionSource();
        downloader.DownloadFileCompleted += (_, args) =>
        {
            if (args.Error != null)
            {
                taskCompletionSource.SetException(args.Error);
                return;
            }

            Dispatcher.UIThread.InvokeAsync(() => { DownloadedCount++; });
            taskCompletionSource.SetResult();
        };
        downloader.DownloadProgressChanged += (_, e) =>
        {
            if (updateStopwatch.ElapsedMilliseconds < 250)
                return;
            updateStopwatch.Restart();
            var totalSize = e.TotalBytesToReceive;
            var downloadedSize = e.ReceivedBytesSize;
            var downloadSpeed = e.BytesPerSecondSpeed;

            var eta = TimeSpanHelper.FromSecondsSafe(downloadSpeed == 0
                ? 0
                : (long)((totalSize - downloadedSize) / downloadSpeed));
            Dispatcher.UIThread.InvokeAsync(() =>
            {
                info.FileSize = totalSize;
                info.DownloadedSize = downloadedSize;
                info.DownloadSpeed = downloadSpeed;
                info.TimeToComplete = eta;
            });
        };
        token.Register(() => { taskCompletionSource.SetCanceled(token); });
        await downloader.StartAsync(token);
        await taskCompletionSource.Task;
        info.State = DownloadState.Completed;
        // DownloadTasks.Remove(info);
        Logger.LogInformation("下载完成 {}({})", fileName, file.ArchiveDownloadUrl);
    }

    private async Task WriteDeploymentManifestAsync(DeploymentLock deploymentLock, CancellationToken cancellationToken)
    {
        await File.WriteAllTextAsync(Path.Combine(UpdateTempPath, "FileMap.json"), DistributionInfo.FileMapJson,
            cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(UpdateTempPath, "FileMap.json.sig"),
            DistributionInfo.FileMapSignature, cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(UpdateTempPath, "Deployment.lock"),
            JsonSerializer.Serialize(deploymentLock), cancellationToken);
    }

    public async Task StopDownloading()
    {
        Logger.LogInformation("应用更新下载停止。");
        IsCanceled = true;
        var cts = _downloadCancellationTokenSource;
        if (cts != null)
        {
            try
            {
                await cts.CancelAsync();
            }
            catch (Exception e)
            {
                // ignored
            }
        }

        // 先等在途下载任务收敛（释放文件句柄）再删目录；超时即放弃等待，避免按钮长时间挂起。
        var downloadTask = _downloadTask;
        if (downloadTask != null)
        {
            try
            {
                await downloadTask.WaitAsync(StopDownloadingWaitTimeout);
            }
            catch (TimeoutException)
            {
                Logger.LogWarning("等待下载任务结束超时（{Timeout}），继续清理临时文件。", StopDownloadingWaitTimeout);
            }
            catch (OperationCanceledException)
            {
                // 下载任务已因本次取消而结束，属正常收敛路径。
            }
            catch (Exception e)
            {
                Logger.LogWarning(e, "等待下载任务结束时出错，继续清理临时文件。");
            }
        }

        // 只在自己仍是当前 CTS 时才置空：避免旧任务的收尾把新一次下载的 CTS 清掉。
        if (cts != null && ReferenceEquals(_downloadCancellationTokenSource, cts))
        {
            _downloadCancellationTokenSource = null;
        }

        Settings.LastUpdateStatus = UpdateStatus.UpToDate;
        CurrentWorkingStatus = UpdateWorkingStatus.Idle;
        SetInstallBlockedDuringClass(false);
        _hasDeferredAutoInstall = false;
        await RemoveDownloadedFiles(true);
    }

    public async Task RemoveDownloadedFiles(bool isCancel)
    {
        for (var attempt = 0; attempt <= RemoveTempDirectoryRetryCount; attempt++)
        {
            try
            {
                Directory.Delete(UpdateTempPath, true);
                break;
            }
            catch (DirectoryNotFoundException)
            {
                // 目录本就不存在（首次运行或上一轮已删干净），属正常状态：只记 Debug，不重试、不阻塞、不记 Error。
                Logger.LogDebug("下载临时目录本就不存在，无需清理。");
                break;
            }
            catch (Exception ex)
            {
                if (attempt == RemoveTempDirectoryRetryCount)
                {
                    Logger.LogError(ex, "移除下载临时文件失败。");
                    break;
                }

                Logger.LogWarning(ex, "移除下载临时文件失败，{Delay}ms 后重试（第 {Attempt} 次）。",
                    RemoveTempDirectoryRetryDelay.TotalMilliseconds, attempt + 1);
                await Task.Delay(RemoveTempDirectoryRetryDelay);
            }
        }

        if (!isCancel)
        {
            return;
        }
        await CheckUpdateAsync(isCancel:true);
    }
    

    public Task ExtractUpdateAsync() => ExtractUpdateAsync(isAutoUpdate: false);

    internal async Task ExtractUpdateAsync(bool isAutoUpdate)
    {
        DeployErrorException = null;
        if (!AllowedPackageTypes.Contains(AppBase.Current.PackagingType))
        {
            return;
        }

        // 强制规则：正在上课时禁止执行更新包安装/部署（仅限制安装，不影响检查与下载）。
        if (IsCurrentlyOnClass())
        {
            Logger.LogInformation("当前正在上课，已按强制规则暂缓安装更新包（已保留下载文件）。");
            SetInstallBlockedDuringClass(true);
            if (isAutoUpdate)
            {
                _hasDeferredAutoInstall = true;
            }
            return;
        }

        SetInstallBlockedDuringClass(false);
        _hasDeferredAutoInstall = false;
        CurrentWorkingStatus = UpdateWorkingStatus.ExtractingUpdates;
        try
        {
            Logger.LogInformation("正在部署应用更新");
            var pendingUpdate = LoadPendingUpdate();
            if (pendingUpdate?.SourceId is UpdateSourceIds.GitHub or UpdateSourceIds.GitCode)
            {
                await DeploySinglePackageUpdateAsync(pendingUpdate);
                return;
            }

            var (fileMap, deploymentLock) = await VerifyDeploymentArtifactsAsync();

            Logger.LogInformation("正在解压并检验文件完整性");

            var root = CommonDirectories.AppPackageRoot;

            Logger.LogTrace("DeployRoot = {}", root);
            var extractedPath = Path.Combine(UpdateTempPath, "extracted");
            if (!Directory.Exists(extractedPath))
            {
                Directory.CreateDirectory(extractedPath);
            }

            await ExtractAndVerifyArchivesAsync(fileMap, deploymentLock, extractedPath);
            ResolveDeploymentNumber(fileMap, root);
            await VerifyDeploymentTargetsAsync(fileMap, deploymentLock, root, extractedPath);
            Logger.LogInformation("Variables: {}", JsonSerializer.Serialize(fileMap.Variables));

            Logger.LogInformation("正在准备部署");

            var appPath = await CopyDeployedFilesAsync(fileMap, deploymentLock, root, extractedPath);
            await ChmodExecutableOnLinuxAsync(root);
            File.Copy(Path.Combine(UpdateTempPath, "FileMap.json"), Path.Combine(appPath, "files.json"));
            ConfigureFileHelper.SaveConfig(Path.Combine(appPath, "files.uvars.json"), fileMap.Variables);

            Logger.LogInformation("正在激活新的部署");
            await ActivateDeploymentAsync(appPath, root);

            Settings.LastUpdateStatus = UpdateStatus.UpdateDeployed;
            Logger.LogInformation("部署成功");
            await RemoveDownloadedFiles(false);
        }
        catch (Exception e)
        {
            DeployErrorException = e;
            Logger.LogError(e, "无法部署应用更新");
            await RemoveDownloadedFiles(true);
        }
        finally
        {
            CurrentWorkingStatus = UpdateWorkingStatus.Idle;
        }
    }

    /// <summary>
    /// 读取并校验下载阶段落盘的部署清单：锁文件的清单哈希、子频道、签名三道检查，
    /// 任何一道不过都直接抛错终止部署。
    /// </summary>
    private async Task<(FileMap FileMap, DeploymentLock DeploymentLock)> VerifyDeploymentArtifactsAsync()
    {
        var fileMapJson = await File.ReadAllTextAsync(Path.Combine(UpdateTempPath, "FileMap.json"));
        var fileMapSig = await File.ReadAllTextAsync(Path.Combine(UpdateTempPath, "FileMap.json.sig"));
        var deploymentLock = ConfigureFileHelper.LoadConfigUnWrapped<DeploymentLock>(Path.Combine(UpdateTempPath, "Deployment.lock"), false);
        if (!deploymentLock.FileMapSha512.SequenceEqual(SHA512.HashData(Encoding.UTF8.GetBytes(fileMapJson))))
        {
            throw new InvalidOperationException(Localization.FileHashMismatch);
        }
        if (deploymentLock.SubChannel != GetCurrentSubChannel())
        {
            throw new InvalidOperationException(Localization.UpdateNotForChannel);
        }
        var publicKey =
            AppBase.Current.IsDevelopmentBuild && !string.IsNullOrWhiteSpace(Settings.DebugPublicKeyOverride)
                ? Settings.DebugPublicKeyOverride
                : MetadataPublisherPublicKey;
        var valid = DetachedSignatureProcessor.VerifyDetachedSignature(fileMapJson,
            Encoding.UTF8.GetBytes(fileMapSig), publicKey);
        if (!valid)
        {
            throw new InvalidOperationException(Localization.ManifestSignatureVerificationFailed);
        }

        var fileMap = JsonSerializer.Deserialize<FileMap>(fileMapJson);
        if (fileMap == null)
        {
            throw new InvalidOperationException(Localization.ManifestParseFailed);
        }

        return (fileMap, deploymentLock);
    }

    /// <summary>
    /// 把分档压缩包解压到临时目录并逐个做 SHA512 完整性校验。
    /// 差量复用的文件（记录在锁文件的 ExistedFiles 里）跳过解压，部署时直接从旧部署拷贝。
    /// </summary>
    private async Task ExtractAndVerifyArchivesAsync(FileMap fileMap, DeploymentLock deploymentLock, string extractedPath)
    {
        foreach (var (id, component) in fileMap.Components)
        {
            var existedFiles = deploymentLock.ExistedFiles.GetValueOrDefault(id, []);

            foreach (var (path, fileInfo) in component.Files.Where(x =>
                         !component.AllowDiffUpdate || !existedFiles.Contains(x.Key)))
            {
                var hashHex = Convert.ToHexString(fileInfo.FileSha512);
                var fullPath = Path.Combine(extractedPath, hashHex[..2], hashHex);
                if (!Directory.Exists(Path.GetDirectoryName(fullPath)))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(fullPath) ?? throw new InvalidOperationException("Path is null"));
                }

                Logger.LogTrace("正在解压：{}({})", path, fullPath);
                await using (var file = File.OpenWrite(fullPath))
                {
                    await using var archive = File.OpenRead(Path.Combine(UpdateTempPath, hashHex[..2], hashHex));
                    archive.Position = 0;
                    await using var gZipStream = new GZipStream(archive, CompressionMode.Decompress);
                    await gZipStream.CopyToAsync(file);
                }

                await using (var file = File.OpenRead(fullPath))
                {
                    var hash = await SHA512.HashDataAsync(file);
                    if (!hash.SequenceEqual(fileInfo.FileSha512))
                    {
                        throw new InvalidOperationException(string.Format(Localization.FileSha512MismatchFmt, id, path));
                    }
                }
            }
        }
    }

    /// <summary>
    /// 在 app 根目录下找第一个未被占用的部署序号（0-255），写回清单的 number 变量。
    /// 后续组件根目录展开都依赖这个序号，必须先于目标校验执行。
    /// </summary>
    private void ResolveDeploymentNumber(FileMap fileMap, string root)
    {
        Logger.LogTrace("正在检查文件目录");

        var num = 0;
        fileMap.Variables["number"] = num.ToString();
        while (num <= 255 && Directory.Exists(Path.Combine(root,
                   VariableStringHelpers.ExpandString(fileMap.Components["app"].Root, fileMap.Variables))))
        {
            num++;
            fileMap.Variables["number"] = num.ToString();
        }
    }

    /// <summary>
    /// 部署前的目标校验：组件根与文件路径不允许逃出 app 根目录；
    /// 差量文件要求旧部署里确有同哈希副本，其余文件要求解压产物存在，缺一个都终止。
    /// </summary>
    private async Task VerifyDeploymentTargetsAsync(FileMap fileMap, DeploymentLock deploymentLock, string root, string extractedPath)
    {
        foreach (var (id, component) in fileMap.Components)
        {
            var compRoot = Path.Combine(root,
                VariableStringHelpers.ExpandString(component.Root, fileMap.Variables));

            if (!PathHelpers.IsSafePath(root, compRoot) ||
                component.Files.Any(x =>
                    !PathHelpers.IsSafePath(compRoot, x.Key)))
            {
                throw new InvalidOperationException(Localization.InvalidFilePathInManifest);
            }

            var existedFiles = deploymentLock.ExistedFiles.GetValueOrDefault(id, []);
            var existedFilesRoot = deploymentLock.ComponentRoots.GetValueOrDefault(id);

            foreach (var (path, fileInfo) in component.Files)
            {
                var targetPath = Path.Combine(compRoot, path);

                if (component.AllowDiffUpdate && existedFiles.Contains(path) && existedFilesRoot != null)
                {
                    var existedPath = Path.Combine(existedFilesRoot, path);
                    if (Path.Exists(existedPath))
                    {
                        await using var file = File.OpenRead(existedPath);
                        var hash = await SHA512.HashDataAsync(file);
                        if (hash.SequenceEqual(fileInfo.FileSha512))
                        {
                            Logger.LogTrace("Deploy Check EXISTED {} -> {}", existedPath, targetPath);
                            continue;
                        }
                    }
                }

                var hashHex = Convert.ToHexString(fileInfo.FileSha512);
                var fullPath = Path.Combine(extractedPath, hashHex[..2], hashHex);
                if (File.Exists(fullPath))
                {
                    Logger.LogTrace("Deploy EXISTED {} -> {}", fullPath, targetPath);
                    continue;
                }

                throw new InvalidOperationException(string.Format(Localization.DeploymentSourceNotFoundFmt, id, path));
            }
        }
    }

    /// <summary>准备 app 部署目录（必要时打 .partial 标记）并并行拷贝全部文件，返回 app 部署目录路径。</summary>
    private async Task<string> CopyDeployedFilesAsync(FileMap fileMap, DeploymentLock deploymentLock,
        string root, string extractedPath)
    {
        var appPath = Path.Combine(root,
            VariableStringHelpers.ExpandString(fileMap.Components["app"].Root, fileMap.Variables));
        if (!Directory.Exists(appPath))
        {
            Directory.CreateDirectory(appPath);
            await File.WriteAllTextAsync(Path.Combine(appPath, ".partial"), "");
        }

        foreach (var (id, component) in fileMap.Components)
        {
            var existedFiles = deploymentLock.ExistedFiles.GetValueOrDefault(id, []);
            var existedFilesRoot = deploymentLock.ComponentRoots.GetValueOrDefault(id);
            var compRoot = Path.Combine(root,
                VariableStringHelpers.ExpandString(component.Root, fileMap.Variables));

            await Parallel.ForEachAsync(component.Files, new ParallelOptions()
            {
                MaxDegreeOfParallelism = 16
            }, (pair, token) =>
            {
                CopyDeployedFile(pair, component.AllowDiffUpdate, existedFiles, existedFilesRoot, compRoot, extractedPath);
                return ValueTask.CompletedTask;
            });
        }

        return appPath;
    }

    /// <summary>拷贝单个部署文件：差量文件从旧部署副本拷，其余从解压产物拷。</summary>
    private void CopyDeployedFile(KeyValuePair<string, FileMapFile> pair, bool allowDiffUpdate,
        List<string> existedFiles, string? existedFilesRoot, string compRoot, string extractedPath)
    {
        var (path, fileInfo) = pair;
        var targetPath = Path.Combine(compRoot, path);
        var dir = Path.GetDirectoryName(targetPath);
        if (dir != null && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        if (allowDiffUpdate && existedFiles.Contains(path) && existedFilesRoot != null)
        {
            var existedPath = Path.Combine(existedFilesRoot, path);

            Logger.LogTrace("Deploy Copy EXISTED {} -> {}", existedPath, targetPath);
            File.Copy(existedPath, targetPath, true);
            return;
        }

        var hashHex = Convert.ToHexString(fileInfo.FileSha512);
        var fullPath = Path.Combine(extractedPath, hashHex[..2], hashHex);
        Logger.LogTrace("Deploy Copy {} -> {}", fullPath, targetPath);
        File.Copy(fullPath, targetPath, true);
    }

    /// <summary>Linux 的 folder 形态部署后需要手动补可执行位，Windows 与其它打包形态跳过。</summary>
    private async Task ChmodExecutableOnLinuxAsync(string root)
    {
        if (!OperatingSystem.IsLinux() || AppBase.Current.PackagingType != "folder")
        {
            return;
        }
        using var proc = Process.Start(new ProcessStartInfo("chmod",
        [
            "+x",
            Path.GetFullPath(Path.Combine(root,
                "ClassFabric"))
        ]));
        var task = proc?.WaitForExitAsync();
        if (task != null)
        {
            await task;
        }
    }

    /// <summary>
    /// 激活新部署并标记旧部署待清扫：写 .current/.destroy 标记、摘掉 .partial。
    /// 其余部署目录也统一打 .destroy——只摘 .current 的话，手动解压覆盖出来的
    /// 无标记旧目录永远清不掉，旧版文件会一直赖在磁盘上。
    /// </summary>
    private async Task ActivateDeploymentAsync(string appPath, string root)
    {
        await File.WriteAllTextAsync(Path.Combine(appPath, ".current"), "");
        await File.WriteAllTextAsync(Path.Combine(Environment.CurrentDirectory, ".destroy"), "");
        File.Delete(Path.Combine(appPath, ".partial"));
        foreach (var deployment in Directory.GetDirectories(root)
                     .Where(x => Path.GetFileName(x).StartsWith("app")
                                 && Path.GetFullPath(Path.Combine(root, x)) != Path.GetFullPath(Environment.CurrentDirectory)
                                 && Path.GetFullPath(Path.Combine(root, x)) != Path.GetFullPath(appPath)))
        {
            File.Delete(Path.Combine(deployment, ".current"));
            await File.WriteAllTextAsync(Path.Combine(deployment, ".destroy"), "");
        }
    }

    public void CleanupPrevDeployments()
    {
        var root = Path.GetFullPath(CommonDirectories.AppPackageRoot);
        if (!Directory.Exists(root))
        {
            return;
        }

        var currentDir = Path.GetFullPath(Environment.CurrentDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var rootTrimmed = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        // 仅当当前进程确实运行在 root\app-* 部署子目录内且未开启多实例调试时，
        // 才连带清扫手动覆盖安装/解压留下的无 .destroy 标记旧目录。
        var allowUnmarkedCleanup = !File.Exists(Path.Combine(root, "Debug_MultiInstancesMode"))
            && string.Equals(Path.GetDirectoryName(currentDir), rootTrimmed, StringComparison.OrdinalIgnoreCase)
            && Path.GetFileName(currentDir).StartsWith("app-", StringComparison.OrdinalIgnoreCase);

        foreach (var deployment in Directory.GetDirectories(root)
                     .Where(x =>
                     {
                         var name = Path.GetFileName(x);
                         if (!name.StartsWith("app", StringComparison.OrdinalIgnoreCase))
                         {
                             return false;
                         }

                         var fullPath = Path.GetFullPath(Path.Combine(root, x))
                             .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                         if (string.Equals(fullPath, currentDir, StringComparison.OrdinalIgnoreCase))
                         {
                             return false;
                         }

                         if (File.Exists(Path.Combine(fullPath, ".destroy")))
                         {
                             return true;
                         }

                         return allowUnmarkedCleanup
                             && name.StartsWith("app-", StringComparison.OrdinalIgnoreCase)
                             && !File.Exists(Path.Combine(fullPath, ".partial"));
                     }))
        {
            Logger.LogInformation("正在清理先前的部署：{}", deployment);
            try
            {
                Directory.Delete(Path.Combine(root, deployment), true);
            }
            catch (Exception e)
            {
                Logger.LogError(e, "无法清理部署 {}", deployment);
            }
        }
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var lessonsService = IAppHost.TryGetService<ILessonsService>();
        if (lessonsService != null)
        {
            _lessonsService = lessonsService;
            lessonsService.CurrentTimeStateChanged += LessonsServiceOnCurrentTimeStateChanged;
            lessonsService.PostMainTimerTicked += LessonsServiceOnPostMainTimerTicked;
            if (lessonsService.CurrentState != TimeState.None)
            {
                _lessonsStateReadyTcs.TrySetResult();
            }
        }
        else
        {
            _lessonsStateReadyTcs.TrySetResult();
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        if (_lessonsService != null)
        {
            _lessonsService.CurrentTimeStateChanged -= LessonsServiceOnCurrentTimeStateChanged;
            _lessonsService.PostMainTimerTicked -= LessonsServiceOnPostMainTimerTicked;
            _lessonsService = null;
        }
        return Task.CompletedTask;
    }

    private void LessonsServiceOnPostMainTimerTicked(object? sender, EventArgs e)
    {
        if (sender is ILessonsService lessonsService)
        {
            lessonsService.PostMainTimerTicked -= LessonsServiceOnPostMainTimerTicked;
        }
        _lessonsStateReadyTcs.TrySetResult();
    }

    private void LessonsServiceOnCurrentTimeStateChanged(object? sender, EventArgs e)
    {
        if (IsCurrentlyOnClass())
        {
            return;
        }

        SetInstallBlockedDuringClass(false);
        if (!_hasDeferredAutoInstall ||
            Settings.UpdateMode < 3 ||
            Settings.LastUpdateStatus != UpdateStatus.UpdateDownloaded ||
            CurrentWorkingStatus != UpdateWorkingStatus.Idle)
        {
            return;
        }

        if (Interlocked.CompareExchange(ref _deferredInstallInProgress, 1, 0) != 0)
        {
            return;
        }

        _ = RunDeferredAutoInstallAsync();
    }

    private async Task RunDeferredAutoInstallAsync()
    {
        try
        {
            Logger.LogInformation("当前已离开上课状态，正在自动补装此前暂缓的更新包。");
            await ExtractUpdateAsync(isAutoUpdate: true);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "下课后自动补装更新失败。");
        }
        finally
        {
            Interlocked.Exchange(ref _deferredInstallInProgress, 0);
        }
    }

    private async Task WaitForLessonsStateReadyAsync()
    {
        try
        {
            await _lessonsStateReadyTcs.Task.WaitAsync(WaitLessonsReadyTimeout);
        }
        catch (TimeoutException)
        {
            Logger.LogDebug("等待课表状态初始化超时，按当前课表状态继续评估更新安装。");
        }
    }


    private async Task DownloadSinglePackageUpdateAsync(PendingUpdateDescriptor descriptor, CancellationTokenSource cts)
    {
        if (string.IsNullOrWhiteSpace(descriptor.AssetName) ||
            !Uri.TryCreate(descriptor.AssetDownloadUrl, UriKind.Absolute, out var downloadUri))
        {
            throw new InvalidOperationException(Localization.PendingUpdateMissingPackageInfo);
        }

        var dlRoot = Path.Combine(UpdateTempPath, SinglePackageDirectoryName);
        Directory.CreateDirectory(dlRoot);
        CurrentWorkingStatus = UpdateWorkingStatus.DownloadingUpdates;
        var cancellationToken = cts.Token;
        IsDownloadingProgressIndeterminate = false;
        DownloadedCount = 0;
        DownloadingCountTotal = 1;
        DownloadTasks.Clear();
        var info = new DownloadTaskInfo
        {
            FileName = descriptor.AssetName,
            Key = descriptor.AssetName
        };
        DownloadTasks.Add(info);

        var options = new DownloadConfiguration()
        {
            ChunkCount = 4,
            ParallelCount = 4,
            ParallelDownload = true,
            BlockTimeout = 60_000,
            HttpClientTimeout = 60_000
        };
        var targetPath = Path.GetFullPath(Path.Combine(dlRoot, descriptor.AssetName));
        var updateStopwatch = Stopwatch.StartNew();
        await using var downloader = DownloadBuilder.New()
            .WithConfiguration(options)
            .WithUrl(downloadUri.ToString())
            .WithFileLocation(targetPath)
            .Build();
        var taskCompletionSource = new TaskCompletionSource();
        downloader.DownloadFileCompleted += (_, args) =>
        {
            if (args.Error != null)
            {
                taskCompletionSource.TrySetException(args.Error);
                return;
            }

            Dispatcher.UIThread.InvokeAsync(() => { DownloadedCount++; });
            taskCompletionSource.TrySetResult();
        };
        downloader.DownloadProgressChanged += (_, e) =>
        {
            if (updateStopwatch.ElapsedMilliseconds < 250)
                return;
            updateStopwatch.Restart();
            var totalSize = e.TotalBytesToReceive;
            var downloadedSize = e.ReceivedBytesSize;
            var downloadSpeed = e.BytesPerSecondSpeed;
            var eta = TimeSpanHelper.FromSecondsSafe(downloadSpeed == 0
                ? 0
                : (long)((totalSize - downloadedSize) / downloadSpeed));
            Dispatcher.UIThread.InvokeAsync(() =>
            {
                info.FileSize = totalSize;
                info.DownloadedSize = downloadedSize;
                info.DownloadSpeed = downloadSpeed;
                info.TimeToComplete = eta;
            });
        };
        info.State = DownloadState.Downloading;
        cancellationToken.Register(() => { taskCompletionSource.TrySetCanceled(cancellationToken); });
        await downloader.StartAsync(cancellationToken);
        await taskCompletionSource.Task;
        info.State = DownloadState.Completed;
        Logger.LogInformation("更新包下载完成：{}", targetPath);
        Settings.LastUpdateStatus = UpdateStatus.UpdateDownloaded;
    }

    private async Task DeploySinglePackageUpdateAsync(PendingUpdateDescriptor descriptor)
    {
        var packagePath = Path.Combine(UpdateTempPath, SinglePackageDirectoryName, descriptor.AssetName ?? "");
        if (!File.Exists(packagePath))
        {
            throw new InvalidOperationException(Localization.DownloadedUpdatePackageNotFound);
        }

        if (descriptor.PackagingType == "installer")
        {
            Logger.LogInformation("正在静默启动更新安装程序：{}", packagePath);
            var startInfo = new ProcessStartInfo(packagePath)
            {
                Arguments = SilentInstallerArguments,
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            Process? process;
            try
            {
                process = Process.Start(startInfo);
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                // ERROR_CANCELLED：用户在 UAC 提示中点了取消，保留已下载的安装包供稍后重试。
                Logger.LogInformation("用户取消了更新安装程序权限确认，已保留已下载的更新包。");
                return;
            }

            if (process == null)
            {
                throw new InvalidOperationException(Localization.SilentInstallerLaunchFailed);
            }

            Settings.LastUpdateStatus = UpdateStatus.UpdateDeployed;
            ClearPendingUpdate();
            SettingsService.SaveSettings("静默更新安装前保存状态");
            // 立即优雅退场释放 Global\ClassIsland.Lock，使静默安装程序无缝覆盖并在完成后自动拉起新版。
            AppBase.Current.Stop();
            return;
        }

        var root = Path.GetFullPath(CommonDirectories.AppPackageRoot);
        var currentDirectory = Path.GetFullPath(Environment.CurrentDirectory);
        if (string.Equals(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                currentDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                Localization.NoDeploymentDirectoryMessage);
        }

        var stagingPath = Path.Combine(UpdateTempPath, "extracted");
        if (Directory.Exists(stagingPath))
        {
            Directory.Delete(stagingPath, true);
        }

        Directory.CreateDirectory(stagingPath);
        Logger.LogInformation("正在解压更新包");
        ZipFile.ExtractToDirectory(packagePath, stagingPath, true);

        var deploymentDirectory = Directory.GetDirectories(stagingPath)
            .FirstOrDefault(x => Path.GetFileName(x).StartsWith("app", StringComparison.Ordinal));
        if (deploymentDirectory == null)
        {
            throw new InvalidOperationException(Localization.UpdatePackageStructureInvalid);
        }

        var deploymentName = Path.GetFileName(deploymentDirectory);
        var uniqueName = MakeUniqueDeploymentName(root, deploymentName);
        if (uniqueName != deploymentName)
        {
            var renamedPath = Path.Combine(stagingPath, uniqueName);
            Directory.Move(deploymentDirectory, renamedPath);
            UpdateDeploymentNumber(stagingPath, deploymentName, uniqueName);
        }

        Logger.LogInformation("正在部署新的应用版本：{}", uniqueName);
        foreach (var entry in Directory.GetFileSystemEntries(stagingPath))
        {
            var target = Path.Combine(root, Path.GetFileName(entry));
            if (Directory.Exists(entry))
            {
                CopyDirectory(entry, target);
            }
            else
            {
                File.Copy(entry, target, true);
            }
        }

        if (OperatingSystem.IsLinux() && AppBase.Current.PackagingType == "folder")
        {
            using var proc = Process.Start(new ProcessStartInfo("chmod",
            [
                "+x",
                Path.GetFullPath(Path.Combine(root, "ClassFabric"))
            ]));
            var task = proc?.WaitForExitAsync();
            if (task != null)
            {
                await task;
            }
        }

        await File.WriteAllTextAsync(Path.Combine(root, uniqueName, ".current"), "");
        await File.WriteAllTextAsync(Path.Combine(Environment.CurrentDirectory, ".destroy"), "");
        // 只认 .destroy 的清扫有个死角：手动解压覆盖或更早版本留下的旧部署目录没有任何标记，
        // 永远清不掉，旧版文件就一直赖在磁盘上。部署新版本时把其余部署目录统统标记掉，
        // 下次启动就只剩这一份。用户数据在 Package 根（Config/Profiles 与部署目录平级），不在此列。
        foreach (var stale in Directory.GetDirectories(root)
                     .Where(x => Path.GetFileName(x).StartsWith("app")
                                 && Path.GetFullPath(Path.Combine(root, x)) != Path.GetFullPath(Path.Combine(root, uniqueName))
                                 && Path.GetFullPath(Path.Combine(root, x)) != Path.GetFullPath(Environment.CurrentDirectory)))
        {
            await File.WriteAllTextAsync(Path.Combine(stale, ".destroy"), "");
        }
        Settings.LastUpdateStatus = UpdateStatus.UpdateDeployed;
        ClearPendingUpdate();
        Logger.LogInformation("部署成功");
        await RemoveDownloadedFiles(false);
    }

    private static string MakeUniqueDeploymentName(string root, string deploymentName)
    {
        if (!Directory.Exists(Path.Combine(root, deploymentName)))
        {
            return deploymentName;
        }

        var separator = deploymentName.LastIndexOf('-');
        var prefix = separator >= 0 ? deploymentName[..separator] : deploymentName;
        var number = separator >= 0 && int.TryParse(deploymentName[(separator + 1)..], out var parsed)
            ? parsed
            : 0;
        string candidate;
        do
        {
            number++;
            candidate = $"{prefix}-{number}";
        } while (Directory.Exists(Path.Combine(root, candidate)));

        return candidate;
    }

    private void UpdateDeploymentNumber(string stagingPath, string deploymentName, string uniqueName)
    {
        var filesJsonPath = Path.Combine(stagingPath, "files.json");
        if (!File.Exists(filesJsonPath))
        {
            return;
        }

        try
        {
            var fileMap = ConfigureFileHelper.LoadConfigUnWrapped<FileMap>(filesJsonPath, false);
            var separator = uniqueName.LastIndexOf('-');
            if (separator >= 0)
            {
                fileMap.Variables["number"] = uniqueName[(separator + 1)..];
            }

            foreach (var (_, component) in fileMap.Components)
            {
                component.Root = component.Root.Replace(deploymentName, uniqueName, StringComparison.Ordinal);
            }

            ConfigureFileHelper.SaveConfig(filesJsonPath, fileMap);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "更新部署目录编号失败，后续差量更新可能回退为全量下载。");
        }
    }

    private static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, directory)));
        }

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            File.Copy(file, Path.Combine(target, Path.GetRelativePath(source, file)), true);
        }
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
