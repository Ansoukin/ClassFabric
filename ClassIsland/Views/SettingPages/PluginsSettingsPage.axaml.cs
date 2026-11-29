using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ClassIsland.Core.Extensions.UI;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Enums.SettingsWindow;
using ClassIsland.Core.Helpers.UI;
using ClassIsland.Core.Models.Plugin;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Shared;
using ClassIsland.Services;
using ClassIsland.ViewModels.SettingsPages;
using CommunityToolkit.Mvvm.Input;
using FluentAvalonia.UI.Controls;
using Microsoft.Extensions.Logging;
using ReactiveUI;
using YamlDotNet.Serialization.NamingConventions;
using YamlDotNet.Serialization;
using Path = System.IO.Path;
using ClassIsland.Assets.Localization.SettingsPage.Plugins;

namespace ClassIsland.Views.SettingPages;

/// <summary>
/// PluginsSettingsPage.xaml 的交互逻辑
/// </summary>
///
[FullWidthPage]
[SettingsPageInfo("classisland.plugins", "插件", "\ue071", "\ue071", SettingsPageCategory.External)]
public partial class PluginsSettingsPage : SettingsPageBase
{
    public PluginsSettingsPageViewModel ViewModel { get; } = IAppHost.GetService<PluginsSettingsPageViewModel>();

    public ILogger<PluginsSettingsPage> Logger => ViewModel.Logger;

    private IStorageProvider? StorageProvider => TopLevel.GetTopLevel(this)?.StorageProvider;

    private CancellationTokenSource DocumentLoadingCancellationTokenSource { get; set; } = new();

    private IDisposable? _pluginMarketExceptionSubscription;

    public PluginsSettingsPage()
    {
        InitializeComponent();
        DataContext = this;

        if (DateTime.Now - ViewModel.SettingsService.Settings.LastRefreshPluginSourceTime >= TimeSpan.FromDays(7))
        {
            _ = ViewModel.PluginMarketService.RefreshPluginSourceAsync();
        }
    }

    private async Task UpdateReadmeDocument()
    {
        if (ViewModel.SelectedDetailPlugin == null)
        {
            ViewModel.ClearReadmeExtras();
            return;
        }
        var plugin = ViewModel.SelectedDetailPlugin;
        // 内置插件包内没有 README 文件，说明文档直接取市场索引里同 ID 条目的在线 README，
        // 与社区插件共用同一份数据来源；市场里没有对应条目时给占位提示。
        string path;
        if (plugin.IsBuiltIn)
        {
            path = ViewModel.PluginMarketService.MergedPlugins.TryGetValue(plugin.Manifest.Id, out var market)
                ? market.Manifest.Readme
                : "";
        }
        else
        {
            path = System.IO.Path.Combine(plugin.PluginFolderPath,
                plugin.Manifest.Readme);
        }
        var uri = new Uri(path, UriKind.RelativeOrAbsolute);

        string document;
        try
        {
            ViewModel.ClearReadmeExtras();
            await DocumentLoadingCancellationTokenSource.CancelAsync();
            DocumentLoadingCancellationTokenSource = new();
            ViewModel.IsLoadingDocument = true;
            document = uri.Scheme switch
            {
                "https" or "http" => await new HttpClient().GetStringAsync(uri,
                    DocumentLoadingCancellationTokenSource.Token),
                "file" => await File.ReadAllTextAsync(path, DocumentLoadingCancellationTokenSource.Token),
                _ => plugin.IsBuiltIn ? Localization.BuiltInReadmeUnavailable : ""
            };
        }
        catch (TaskCanceledException)
        {
            return;
        }
        catch (Exception e)
        {
            document = string.Format(Localization.ReadmeLoadFailed, e.Message);
        }
        finally
        {
            ViewModel.IsLoadingDocument = false;
        }

        // 相对路径图片的补全基址：市场插件相对 README 所在目录，本地插件相对插件目录
        string? baseUrl;
        if (uri.IsAbsoluteUri && uri.Scheme is "https" or "http")
        {
            baseUrl = new Uri(uri, ".").ToString();
        }
        else
        {
            baseUrl = plugin.PluginFolderPath;
        }

        ViewModel.ApplyReadme(MarketReadmeProcessor.Process(document, baseUrl, plugin.Manifest.Name));
    }

    private async void ViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ViewModel.SelectedDetailPlugin):
                await UpdateReadmeDocument();
                break;
        }
    }


    private void ButtonUninstall_OnClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedPluginInfo == null)
            return;
        ViewModel.SelectedPluginInfo.IsUninstalling = true;
        RequestRestart();
    }

    private void ButtonUndoUninstall_OnClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedPluginInfo == null)
            return;
        ViewModel.SelectedPluginInfo.IsUninstalling = false;
    }

    private async void MenuItemPackPlugin_OnClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedPluginInfo == null || StorageProvider == null)
            return;
        PopupHelper.DisableAllPopups();
        var file = await PlatformServices.FilePickerService.SaveFilePickerAsync(new FilePickerSaveOptions()
        {
            Title = Localization.PackPlugin,
            FileTypeChoices = [
                IPluginService.PluginPackageFileType
            ],
            SuggestedFileName = ViewModel.SelectedPluginInfo.Manifest.Id + IPluginService.PluginPackageExtension
        }, TopLevel.GetTopLevel(this) ?? AppBase.Current.GetRootWindow());
        PopupHelper.RestoreAllPopups();

        if (file == null)
            return;
        try
        {
            var topLevel = TopLevel.GetTopLevel(this) ?? AppBase.Current.GetRootWindow();
            using var storageFile = await PlatformServices.FilePickerService.GetFileAsync(file, topLevel)
                                    ?? throw new FileNotFoundException(Localization.CannotOpenPackageFile, file);
            await using var outputStream = await storageFile.OpenWriteAsync();
            if (outputStream.CanSeek)
            {
                outputStream.SetLength(0);
                outputStream.Position = 0;
            }
            await Services.PluginService.PackagePluginAsync(ViewModel.SelectedPluginInfo.Manifest.Id, outputStream);
            var launchPath = PlatformServices.FilePickerService.IsBookmark(file)
                ? file
                : Path.GetDirectoryName(file) ?? file;
            await PlatformServices.LauncherService.LaunchPath(launchPath);
        }
        catch (Exception ex)
        {
            this.ShowErrorToast(string.Format(Localization.PackPluginFailed, ViewModel.SelectedPluginInfo.Manifest.Id), ex);
        }
    }

    private void MenuItemOpenPluginFolder_OnClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedPluginInfo == null)
            return;
        PlatformServices.LauncherService.LaunchPath(ViewModel.SelectedPluginInfo.PluginFolderPath);
    }

    public class PluginInstallPreviewItem : PluginManifest
    {
        public Avalonia.Media.Imaging.Bitmap? IconBitmap { get; set; }
        public string? SourcePath { get; set; }
        public string? SourceName { get; set; }
    }

    private sealed record PluginInstallPreviewRaw(PluginManifest Manifest, string SourcePath, string SourceName, byte[]? IconBytes);

    private async Task<List<PluginInstallPreviewItem>> GetPluginManifestsAsync(IEnumerable<string> fileNames, TopLevel topLevel)
    {
        var raws = new List<PluginInstallPreviewRaw>();

            var deserializer = new DeserializerBuilder()
                .IgnoreUnmatchedProperties()
                .WithTypeConverter(new OSPlatformTypeConverter_Yaml())
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .Build();

        foreach (var fileName in fileNames)
        {
            try
            {
                using var storageFile = await PlatformServices.FilePickerService.GetFileAsync(fileName, topLevel);
                if (storageFile == null ||
                    !Path.GetExtension(storageFile.Name).Equals(IPluginService.PluginPackageExtension,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                await using var packageStream = await storageFile.OpenReadAsync();
                using var pkg = new ZipArchive(packageStream, ZipArchiveMode.Read, true);
                var mf = pkg.GetEntry(Services.PluginService.PluginManifestFileName);
                if (mf == null)
                    continue;

                using var reader = new StreamReader(mf.Open());
                var mfText = await reader.ReadToEndAsync();
                var manifest = deserializer.Deserialize<PluginManifest>(mfText);
                if (manifest == null)
                    continue;

                byte[]? iconBytes = null;

                var iconPath = manifest.Icon?.Replace('\\', '/').TrimStart('/');
                if (!string.IsNullOrWhiteSpace(iconPath))
                {
                    var iconEntry = pkg.GetEntry(iconPath);
                    if (iconEntry != null)
                    {
                        try
                        {
                            await using var iconStream = iconEntry.Open();
                            using var ms = new MemoryStream();
                            await iconStream.CopyToAsync(ms);
                            iconBytes = ms.ToArray();
                        }
                        catch (Exception ex)
                        {
                            Logger.LogWarning(ex, "无法加载插件图标：{Icon}", manifest.Icon);
                        }
                    }
                }
                raws.Add(new PluginInstallPreviewRaw(manifest, fileName, storageFile.Name, iconBytes));
            }
            catch (InvalidDataException)
            {
                Logger.LogWarning("不是有效插件包：{File}", fileName);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "无法读取插件清单：{File}", fileName);
            }
        }

        var manifests = new List<PluginInstallPreviewItem>();
        foreach (var raw in raws)
        {
            var m = raw.Manifest;
            var item = new PluginInstallPreviewItem()
            {
                EntranceAssembly = m.EntranceAssembly,
                Name = m.Name,
                Id = m.Id,
                Description = m.Description,
                Icon = m.Icon,
                Readme = m.Readme,
                Url = m.Url,
                Version = m.Version,
                ApiVersion = m.ApiVersion,
                Author = m.Author,
                Dependencies = m.Dependencies?.ToList() ?? [],
                SupportedOSPlatforms = m.SupportedOSPlatforms?.ToList() ?? [],
                SourcePath = raw.SourcePath,
                SourceName = raw.SourceName
            };

            if (raw.IconBytes is { Length: > 0 })
            {
                try
                {
                    using var ms = new MemoryStream(raw.IconBytes);
                    item.IconBitmap = new Avalonia.Media.Imaging.Bitmap(ms);
                }
                catch (Exception ex)
                {
                    Logger.LogWarning(ex, "Bitmap 创建失败：{Name}", item.Name);
                }
            }

            manifests.Add(item);
        }
        return manifests;
    }

    private async Task ProcessInstallFiles(IEnumerable<string> filePaths)
    {
        if (ViewModel.SettingsService.Settings.IsPluginMarketWarningVisible)
            return;

        var paths = filePaths
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (paths.Count <= 0)
        {
            // this.ShowWarningToast($"请选择有效的 {IPluginService.PluginPackageExtension} 插件包文件。");
            return;
        }

        ViewModel.IsInstallingLocalPlugin = true;
        var topLevel = TopLevel.GetTopLevel(this) ?? AppBase.Current.GetRootWindow();
        List<PluginInstallPreviewItem> manifests;
        manifests = await GetPluginManifestsAsync(paths, topLevel);
        if (manifests.Count == 0)
        {
            ViewModel.IsInstallingLocalPlugin = false;
            this.ShowWarningToast(Localization.NoValidPackagesToast);
            return;
        }

        var contentTemplate = this.TryFindResource("InstallPluginConfirmTemplate", out var templateObj)
            ? templateObj as IDataTemplate
            : null;

        var dialog = new FAContentDialog()
        {
            Title = Localization.InstallConfirmTitle,
            Content = manifests,
            ContentTemplate = contentTemplate,
            PrimaryButtonText = Localization.Install,
            CloseButtonText = Localization.Cancel,
            DefaultButton = FAContentDialogButton.Primary
        };

        ViewModel.IsInstallingLocalPlugin = false;
        var result = await dialog.ShowAsyncAuto(topLevel);
        if (result != FAContentDialogResult.Primary)
            return;

        int success = 0;
        int failed = 0;
        foreach (var m in manifests)
        {
            var path = m.SourcePath;
            if (string.IsNullOrWhiteSpace(path))
            {
                failed++;
                continue;
            }
            path = path.Trim();
            try
            {
                using var storageFile = await PlatformServices.FilePickerService.GetFileAsync(path, topLevel)
                                        ?? throw new FileNotFoundException(Localization.CannotReopenPackageFile, path);
                var dest = Path.Combine(
                    Services.PluginService.PluginsPkgRootPath,
                    Path.GetFileName(m.SourceName ?? storageFile.Name));
                await using var inputStream = await storageFile.OpenReadAsync();
                await using var outputStream = File.Create(dest);
                await inputStream.CopyToAsync(outputStream);
                success++;
            }
            catch (Exception ex)
            {
                failed++;
                this.ShowErrorToast(string.Format(Localization.InstallPluginFailedToast, path), ex);
            }
        }
        if (success > 0)
        {
            this.ShowSuccessToast(string.Format(Localization.InstallSuccessToast, success));
            RequestRestart();
        }
        else if (failed > 0)
        {
            this.ShowWarningToast(string.Format(Localization.InstallFailedToast, failed));
        }
    }

    private async void ButtonInstallFromLocal_OnClick(object sender, RoutedEventArgs e)
    {
        if (StorageProvider == null)
        {
            return;
        }
        ViewModel.IsPluginMarketOperationsPopupOpened = false;
        PopupHelper.DisableAllPopups();
        var file = await PlatformServices.FilePickerService.OpenFilesPickerAsync(new FilePickerOpenOptions()
        {
            Title = Localization.InstallFromLocalDialogTitle,
            FileTypeFilter = [IPluginService.PluginPackageFileType],
            AllowMultiple = true
        }, TopLevel.GetTopLevel(this) ?? AppBase.Current.GetRootWindow());
        PopupHelper.RestoreAllPopups();
        if (file == null || file.Count == 0)
            return;

        await ProcessInstallFiles(file);
    }

    private void MenuItemOpenPluginConfigFolder_OnClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedPluginInfo == null)
            return;
        PlatformServices.LauncherService.LaunchPath(Path.Combine(Services.PluginService.PluginConfigsFolderPath,
            ViewModel.SelectedPluginInfo.Manifest.Id));
    }

    private void ButtonBase_OnClick(object sender, RoutedEventArgs e)
    {
        ViewModel.IsPluginOperationsPopupOpened = false;
    }

    private async void ButtonBaseRefreshPlugins_OnClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.PluginMarketService.RefreshPluginSourceAsync();
    }

    private async void ButtonInstallPlugin_OnClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedPluginInfo == null)
            return;
        await InstallPlugin(ViewModel.SelectedPluginInfo.Manifest.Id);
    }

    [RelayCommand]
    private async Task InstallPlugin(string id)
    {
        List<PluginInfo> resolvedPlugins = [];
        List<string> missingPlugins = [];
        var plugin = ViewModel.PluginMarketService.ResolveMarketPlugin(id);
        if (plugin == null)
        {
            Logger.LogWarning("未找到插件：{}", id);
            return;
        }

        resolvedPlugins.Add(plugin);
        if (plugin.IsNotSupportCurrentOS)
        {
            var result = await new FAContentDialog()
            {
                Title = Localization.UnsupportedOSDialogTitle,
                Content = Localization.UnsupportedOSContent,
                SecondaryButtonText = Localization.Cancel,
                PrimaryButtonText = Localization.DialogContinue,
                DefaultButton = FAContentDialogButton.Secondary
            }.ShowAsyncAuto();
            if (result != FAContentDialogResult.Primary)
            {
                return;
            }
        }
        ResolveDependencies(plugin, resolvedPlugins, missingPlugins);
        if (missingPlugins.Count > 0)
        {
            var result = await new FAContentDialog()
            {
                Title = Localization.MissingDependenciesTitle,
                Content = string.Format(Localization.MissingDependenciesContent,
                          string.Join(Environment.NewLine, missingPlugins)),
                SecondaryButtonText = Localization.Cancel,
                PrimaryButtonText = Localization.DialogContinue,
                DefaultButton = FAContentDialogButton.Secondary
            }.ShowAsyncAuto();
            if (result != FAContentDialogResult.Primary)
            {
                return;
            }
        }
        foreach (var i in resolvedPlugins)
        {
            ViewModel.PluginMarketService.RequestDownloadPlugin(i.Manifest.Id);
        }
    }

    private void ResolveDependencies(PluginInfo plugin, List<PluginInfo> resolvedPlugins, List<string> missingPlugins)
    {
        if (IPluginService.LoadedPluginsIds.Contains(plugin.Manifest.Id) || resolvedPlugins.Contains(plugin))
        {
            return;
        }
        resolvedPlugins.Add(plugin);
        foreach (var i in plugin.Manifest.Dependencies)
        {
            var dep = ViewModel.PluginMarketService.ResolveMarketPlugin(i.Id);
            if (dep == null)
            {
                if (i.IsRequired && !IPluginService.LoadedPluginsIds.Contains(i.Id))
                {
                    missingPlugins.Add(i.Id);
                }
                continue;
            }
            ResolveDependencies(dep, resolvedPlugins, missingPlugins);
        }
    }

    private void MenuItemReloadFromCache_OnClick(object sender, RoutedEventArgs e)
    {
        ViewModel.IsPluginMarketOperationsPopupOpened = false;
        ViewModel.PluginMarketService.LoadPluginSource();
    }

    [RelayCommand]
    private void OpenPluginSourceManager()
    {
        ViewModel.IsPluginMarketOperationsPopupOpened = false;
        OpenDrawer("PluginSourceManageDrawer");
    }

    [RelayCommand]
    private async Task ShowDiagnostic(string pluginId)
    {
        var pluginInfo = ViewModel.MergedPluginsFiltered
            .FirstOrDefault(x => x.Value.Manifest.Id == pluginId).Value;
        var diagnostic = (ViewModel.PluginService as PluginService)?.GetPluginDiagnosticInfo(pluginId);
        if (pluginInfo?.Exception == null && diagnostic == null)
        {
            return;
        }

        var userMessage = diagnostic?.UserMessage ?? Localization.DiagnosticDefaultMessage;
        var technicalDetails = diagnostic?.TechnicalDetails ?? pluginInfo?.Exception?.ToString() ?? Localization.NoTechnicalDetails;
        var dialog = new FAContentDialog
        {
            Title = Localization.PluginDiagnosticTitle,
            Content = new TextBlock { Text = userMessage, TextWrapping = TextWrapping.Wrap },
            IsSecondaryButtonEnabled = true,
            PrimaryButtonText = Localization.OK,
            SecondaryButtonText = Localization.CopyDiagnosticInfo,
            DefaultButton = FAContentDialogButton.Primary
        };

        dialog.SecondaryButtonClick += async (_, _) =>
        {
            var success = false;
            try
            {
                var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
                if (clipboard != null)
                {
                    await clipboard.SetTextAsync(technicalDetails);
                    success = true;
                }
            }
            catch (Exception ex)
            {
                Logger?.LogError(ex, "复制插件诊断信息失败。");
                ToastsHelper.ShowErrorToast(this, Localization.CopyFailedToast);
            }

            if (success)
            {
                ToastsHelper.ShowSuccessToast(this, Localization.DiagnosticCopiedToast);
            }
        };

        await dialog.ShowAsyncAuto();
    }

    private void MenuItemOpenPluginsFolder_OnClick(object sender, RoutedEventArgs e)
    {
        ViewModel.IsPluginMarketOperationsPopupOpened = false;
        PlatformServices.LauncherService.LaunchPath(Services.PluginService.PluginsRootPath);
    }

    private void ButtonBase2_OnClick(object sender, RoutedEventArgs e)
    {
        ViewModel.IsPluginMarketOperationsPopupOpened = false;
    }

    private void ButtonAddPluginSource_OnClick(object sender, RoutedEventArgs e)
    {
        ViewModel.SettingsService.Settings.PluginIndexes.Add(new PluginIndexInfo());
    }

    private void ButtonRemovePluginSource_OnClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedPluginIndexInfo == null)
            return;
        ViewModel.SettingsService.Settings.PluginIndexes.Remove(ViewModel.SelectedPluginIndexInfo);
    }

    private void ListBoxCategory_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ViewModel.UpdateMergedPlugins();
    }


    private void TextBoxFilter_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        Focus();
        ViewModel.UpdateMergedPlugins();
    }

    private void ButtonRestart_OnClick(object sender, RoutedEventArgs e)
    {
        RequestRestart();
    }

    private void ButtonAgreePluginNotice_OnClick(object sender, RoutedEventArgs e)
    {
        ViewModel.SettingsService.Settings.IsPluginMarketWarningVisible = false;
    }

    private void Selector_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ViewModel.SelectedPluginInfo == null)
        {
            ViewModel.IsDetailsShown = false;
            return;
        }

        ViewModel.IsDetailsShown = true;
    }

    private static List<string> GetDraggedLocalFilePaths(DragEventArgs e)
    {
        var result = new List<string>();
        var files = e.DataTransfer.TryGetFiles();
        if (files == null)
            return result;

        foreach (var file in files)
        {
            var path = file.TryGetLocalPath();
            if (!string.IsNullOrWhiteSpace(path))
            {
                result.Add(path);
            }
        }

        return result;
    }

    private void Grid_DragEnter(object sender, DragEventArgs e)
    {
        var files = GetDraggedLocalFilePaths(e);
        if (files.Count == 0 || ViewModel.SettingsService.Settings.IsPluginMarketWarningVisible)
        {
            ViewModel.IsDragEntering = false;
            e.DragEffects = DragDropEffects.None;
            return;
        }

        var supported = files.Count(x => Path.GetExtension(x).Equals(IPluginService.PluginPackageExtension, StringComparison.OrdinalIgnoreCase));
        ViewModel.IsDragEntering = true;
        ViewModel.DragInstallTotalCount = files.Count;
        ViewModel.DragInstallSupportedCount = supported;
        ViewModel.IsDragInstallValid = supported > 0;

        if (supported <= 0)
        {
            ViewModel.DragInstallHintText = string.Format(Localization.DragInvalidHint, IPluginService.PluginPackageExtension);
            ViewModel.DragInstallSubHintText = Localization.DragInvalidSubHint;
            e.DragEffects = DragDropEffects.None;
            return;
        }

        ViewModel.DragInstallHintText = supported == 1 ? Localization.DragInstallHintOne : string.Format(Localization.DragInstallHintMany, supported);
        var ignored = files.Count - supported;
        ViewModel.DragInstallSubHintText = ignored > 0 ? string.Format(Localization.DragIgnoreFiles, ignored) : string.Format(Localization.DragMultiSelectHint, IPluginService.PluginPackageExtension);
        e.DragEffects = DragDropEffects.Copy;
    }
    private async void Grid_Drop(object sender, DragEventArgs e)
    {
        ViewModel.IsDragEntering = false;
        if (ViewModel.SettingsService.Settings.IsPluginMarketWarningVisible)
            return;

        var files = GetDraggedLocalFilePaths(e);
        if (files.Count == 0)
            return;

        await ProcessInstallFiles(files.Where(x => Path.GetExtension(x).Equals(IPluginService.PluginPackageExtension, StringComparison.OrdinalIgnoreCase)));
    }

    private void Grid_DragLeave(object sender, DragEventArgs e)
    {
        ViewModel.IsDragEntering = false;
        ViewModel.IsDragInstallValid = false;
    }

    private void PluginsSettingsPage_OnLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.Activate();
        // 市场索引已就绪（本地缓存命中）时，进入页面立刻把内置插件列表图标补齐
        ViewModel.RefreshBuiltInMarketResources();
        ViewModel.PropertyChanged += ViewModelOnPropertyChanged;
        ViewModel.PluginMarketService.RestartRequested += OnPluginMarketServiceOnRestartRequested;
        ((INotifyCollectionChanged)ViewModel.PluginMarketService.MergedPlugins).CollectionChanged += MergedPluginsOnCollectionChanged;
        _pluginMarketExceptionSubscription ??= ViewModel.PluginMarketService
            .ObservableForProperty(x => x.Exception)
            .Subscribe(_ =>
            {
                if (ViewModel.PluginMarketService.Exception != null)
                {
                    this.ShowErrorToast(Localization.LoadPluginSourceFailedToast, ViewModel.PluginMarketService.Exception);
                }
            });
    }

    /// <summary>
    /// 合并标志：市场索引就绪时 MergedPlugins 会连续触发大量集合变更，
    /// 用单个后台派发把重试请求并成一次，避免对着同一个详情反复拉 README。
    /// </summary>
    private int _builtinDetailRetryPending;

    private void MergedPluginsOnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (Interlocked.Exchange(ref _builtinDetailRetryPending, 1) == 1)
        {
            return;
        }
        Dispatcher.UIThread.Post(() =>
        {
            _builtinDetailRetryPending = 0;
            // 市场索引可能晚于页面加载才就绪（首次启动后台下载、手动刷新等），
            // 就绪后在这里把内置插件列表图标与当前详情的资源自动补上。
            ViewModel.RefreshBuiltInMarketResources();
            if (ViewModel.SelectedDetailPlugin is { IsBuiltIn: true } info)
            {
                ViewModel.ApplyBuiltInMarketResources(info);
                _ = UpdateReadmeDocument();
            }
        }, DispatcherPriority.Background);
    }

    private void OnPluginMarketServiceOnRestartRequested(object? sender, EventArgs args)
    {
        if (ViewModel.PluginMarketService.MergedPlugins.Any(x => x.Value.DownloadProgress?.IsDownloading == true))
        {
            return;
        }
        RequestRestart();
    }

    private void PluginsSettingsPage_OnUnloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged -= ViewModelOnPropertyChanged;
        ViewModel.PluginMarketService.RestartRequested -= OnPluginMarketServiceOnRestartRequested;
        ((INotifyCollectionChanged)ViewModel.PluginMarketService.MergedPlugins).CollectionChanged -= MergedPluginsOnCollectionChanged;
        _pluginMarketExceptionSubscription?.Dispose();
        _pluginMarketExceptionSubscription = null;
        ViewModel.Deactivate();
    }

    private void ButtonOpenMarket_OnClick(object sender, RoutedEventArgs e)
    {
        ViewModel.PluginCategoryIndex = 0;
    }

    private void ButtonOpenBuiltInList_OnClick(object sender, RoutedEventArgs e)
    {
        ViewModel.IsBuiltInPluginsView = true;
    }

    private void ButtonBackToPluginList_OnClick(object sender, RoutedEventArgs e)
    {
        ViewModel.IsBuiltInPluginsView = false;
        // 回到市场列表时把详情还原为上次选中的市场插件；没有选中过就清空详情区。
        ViewModel.SelectedBuiltInPluginInfo = null;
        ViewModel.SelectedDetailPlugin = ViewModel.SelectedPluginInfo;
    }

    private void MenuItemManagePluginSources_OnClick(object? sender, RoutedEventArgs e)
    {
        // 这里清除掉来自 PopupBase 的调用堆栈，防止出现打开抽屉命令执行事件传播错误的问题。
        Dispatcher.UIThread.InvokeAsync(OpenPluginSourceManager);
    }

    private void MenuItemPluginUpdateSettings_OnClick(object? sender, RoutedEventArgs e)
    {
        // 这里清除掉来自 PopupBase 的调用堆栈，防止出现打开抽屉命令执行事件传播错误的问题。
        Dispatcher.UIThread.InvokeAsync(() => OpenDrawer("PluginUpdateSettingsDrawer"));
    }
}
