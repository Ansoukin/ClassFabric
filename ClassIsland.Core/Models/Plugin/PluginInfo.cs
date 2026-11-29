using System.IO;
using System.Text.Json.Serialization;
using ClassIsland.Core.Abstractions.Models.Marketplace;
using ClassIsland.Core.Enums;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ClassIsland.Core.Models.Plugin;

/// <summary>
/// 插件信息
/// </summary>
public class PluginInfo : ObservableRecipient, IMarketplaceItemInfo
{
    private DownloadProgress? _downloadProgress;
    private bool _isAvailableOnMarket = false;
    private PluginManifest _manifest = new();
    private bool _restartRequired = false;
    private bool _isUpdateAvailable = false;
    private long _downloadCount = 0;
    private long _starsCount = 0;
    private bool _isNotSupportCurrentOS = false;
    private bool _isBuiltIn = false;

    /// <summary>
    /// 插件元数据
    /// </summary>
    public PluginManifest Manifest
    {
        get => _manifest;
        set
        {
            if (Equals(value, _manifest)) return;
            _manifest = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 插件是否存在于本地
    /// </summary>
    [JsonIgnore]
    public bool IsLocal { get; internal set; } = false;

    /// <summary>
    /// 插件是否已启用
    /// </summary>
    [JsonIgnore]
    public bool IsEnabled
    {
        get
        {
            if (!IsLocal)
                return false;
            return !File.Exists(Path.Combine(PluginFolderPath, ".disabled"));
        }
        set
        {
            if (!IsLocal)
                throw new InvalidOperationException("无法为不存在本地的插件设置启用状态。");
            var path = Path.Combine(PluginFolderPath, ".disabled");
            RestartRequired = true;
            if (value)
            {
                File.Delete(path);
            }
            else
            {
                File.WriteAllText(path, "");
            }
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 插件是否将要卸载
    /// </summary>
    [JsonIgnore]
    public bool IsUninstalling
    {
        get
        {
            if (!IsLocal)
                return false;
            return File.Exists(Path.Combine(PluginFolderPath, ".uninstall"));
        }
        set
        {
            if (!IsLocal)
                throw new InvalidOperationException("无法为不存在本地的插件设置将要卸载状态。");
            var path = Path.Combine(PluginFolderPath, ".uninstall");
            if (value)
            {
                File.WriteAllText(path, "");
            }
            else
            {
                File.Delete(path);
            }   
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 插件文件路径。
    /// </summary>
    [JsonIgnore]
    public string PluginFolderPath { get; internal set; } = "";

    /// <summary>
    /// 图标真实路径
    /// </summary>
    /// <remarks>
    /// 内置插件的展示图标取自市场索引，补齐时机晚于列表首次渲染，
    /// 所以这里必须发属性变更通知，列表卡片绑定才能跟着刷新。
    /// </remarks>
    public string RealIconPath
    {
        get => _realIconPath;
        set
        {
            if (_realIconPath == value)
            {
                return;
            }
            _realIconPath = value;
            OnPropertyChanged();
        }
    }

    private string _realIconPath = "";

    /// <summary>
    /// 插件加载时错误
    /// </summary>
    [JsonIgnore]
    public Exception? Exception { get; internal set; }

    /// <summary>
    /// 插件加载状态
    /// </summary>
    [JsonIgnore]
    public PluginLoadStatus LoadStatus { get; internal set; } = PluginLoadStatus.NotLoaded;

    /// <inheritdoc />
    [JsonIgnore]
    public IMarketplaceItemManifest ManifestReadonly => Manifest;

    /// <summary>
    /// 是否在插件市场上可用
    /// </summary>
    [JsonIgnore]
    public bool IsAvailableOnMarket
    {
        get => _isAvailableOnMarket;
        set
        {
            if (value == _isAvailableOnMarket) return;
            _isAvailableOnMarket = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 关联的下载进度
    /// </summary>
    [JsonIgnore]
    public DownloadProgress? DownloadProgress
    {
        get => _downloadProgress;
        set
        {
            if (Equals(value, _downloadProgress)) return;
            _downloadProgress = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 需要重启
    /// </summary>
    [JsonIgnore]
    public bool RestartRequired
    {
        get => _restartRequired;
        set
        {
            if (value == _restartRequired) return;
            _restartRequired = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 插件是否有更新可用。
    /// </summary>
    [JsonIgnore]
    public bool IsUpdateAvailable
    {
        get => _isUpdateAvailable;
        set
        {
            if (value == _isUpdateAvailable) return;
            _isUpdateAvailable = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 插件是否支持当前的操作系统。
    /// </summary>
    [JsonIgnore]
    public bool IsNotSupportCurrentOS
    {
        get => _isNotSupportCurrentOS;
        set
        {
            if (value == _isNotSupportCurrentOS) return;
            _isNotSupportCurrentOS = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 插件下载量
    /// </summary>
    public long DownloadCount
    {
        get => _downloadCount;
        set
        {
            if (value == _downloadCount) return;
            _downloadCount = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 插件 Stars 数量
    /// </summary>
    public long StarsCount
    {
        get => _starsCount;
        set
        {
            if (value == _starsCount) return;
            _starsCount = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 是否为随应用分发的内置插件。内置插件无本地安装目录，禁用/卸载/更新等操作不适用。
    /// </summary>
    [JsonIgnore]
    public bool IsBuiltIn
    {
        get => _isBuiltIn;
        internal set
        {
            if (value == _isBuiltIn) return;
            _isBuiltIn = value;
            OnPropertyChanged();
        }
    }
}
