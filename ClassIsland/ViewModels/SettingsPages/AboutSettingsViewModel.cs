using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using ClassIsland.Core.Abstractions.Services.Management;
using ClassIsland.Models;
using ClassIsland.Models.AllContributors;
using ClassIsland.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using AboutLoc = ClassIsland.Assets.Localization.SettingsPage.About.Localization;

namespace ClassIsland.ViewModels.SettingsPages;

public class AboutSettingsViewModel(IManagementService managementService, SettingsService settingsService, DiagnosticService diagnosticService) : ObservableRecipient
{
    /// <summary>贡献人员行最多叠放的头像数。</summary>
    private const int ContributorStackLimit = 7;

    public IManagementService ManagementService { get; } = managementService;
    public SettingsService SettingsService { get; } = settingsService;
    public DiagnosticService DiagnosticService { get; } = diagnosticService;
    private int _appIconClickCount = 0;
    private string _diagnosticInfo = "";
    private bool _isRefreshingContributors;
    private string _license = "";
    private string _sayings = AboutLoc.EchoIdle;
    private ObservableCollection<string> _sayingsCollection = [];
    private ObservableCollection<NuGetLicenseInfo> _thirdPartyLibs = [];
    private bool _isSayingBusy = false;
    private int _clickCount = 0;
    private int _appInfoClickCount = 0;
    private string _contributorSearch = "";
    private string _thirdPartySearch = "";
    private IReadOnlyList<Contributor> _filteredContributors = [];
    private IReadOnlyList<Contributor> _topContributors = [];
    private string _extraContributorsText = "";
    private IReadOnlyList<NuGetLicenseInfo> _filteredThirdPartyLibs = [];

    public int AppIconClickCount
    {
        get => _appIconClickCount;
        set
        {
            if (value == _appIconClickCount) return;
            _appIconClickCount = value;
            OnPropertyChanged();
        }
    }

    public string DiagnosticInfo
    {
        get => _diagnosticInfo;
        set
        {
            if (value == _diagnosticInfo) return;
            _diagnosticInfo = value;
            OnPropertyChanged();
        }
    }

    public bool IsRefreshingContributors
    {
        get => _isRefreshingContributors;
        set
        {
            if (value == _isRefreshingContributors) return;
            _isRefreshingContributors = value;
            OnPropertyChanged();
        }
    }

    public string License
    {
        get => _license;
        set
        {
            if (value == _license) return;
            _license = value;
            OnPropertyChanged();
        }
    }

    public string Sayings
    {
        get => _sayings;
        set
        {
            if (value == _sayings) return;
            _sayings = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsEchoIdle));
            OnPropertyChanged(nameof(IsEchoMedium));
            OnPropertyChanged(nameof(IsEchoLong));
        }
    }

    /// <summary>回声洞还没点过时显示的是待机提示，界面用更小更淡的样式。</summary>
    /// <summary>较长的句子（61–160 字）缩小字号。</summary>
    public bool IsEchoMedium => _sayings.Length is > 60 and <= 160;

    /// <summary>很长的句子（超过 160 字）进一步缩小并改用常规字重。</summary>
    public bool IsEchoLong => _sayings.Length > 160;

    public bool IsEchoIdle => _sayings == AboutLoc.EchoIdle;

    public ObservableCollection<string> SayingsCollection
    {
        get => _sayingsCollection;
        set
        {
            if (Equals(value, _sayingsCollection)) return;
            _sayingsCollection = value;
            OnPropertyChanged();
        }
    }

    public ObservableCollection<NuGetLicenseInfo> ThirdPartyLibs
    {
        get => _thirdPartyLibs;
        set
        {
            if (Equals(value, _thirdPartyLibs)) return;
            _thirdPartyLibs = value;
            OnPropertyChanged();
            RefreshThirdPartyLibs();
        }
    }

    public Random Random { get; set; } = new();

    public bool IsSayingBusy
    {
        get => _isSayingBusy;
        set
        {
            if (value == _isSayingBusy) return;
            _isSayingBusy = value;
            OnPropertyChanged();
        }
    }

    public int ClickCount
    {
        get => _clickCount;
        set
        {
            if (value == _clickCount) return;
            _clickCount = value;
            OnPropertyChanged();
        }
    }

    public int AppInfoClickCount
    {
        get => _appInfoClickCount;
        set
        {
            if (value == _appInfoClickCount) return;
            _appInfoClickCount = value;
            OnPropertyChanged();
        }
    }

    public string ContributorSearch
    {
        get => _contributorSearch;
        set
        {
            if (value == _contributorSearch) return;
            _contributorSearch = value;
            OnPropertyChanged();
            RefreshContributors();
        }
    }

    public string ThirdPartySearch
    {
        get => _thirdPartySearch;
        set
        {
            if (value == _thirdPartySearch) return;
            _thirdPartySearch = value;
            OnPropertyChanged();
            RefreshThirdPartyLibs();
        }
    }

    /// <summary>按搜索词过滤后的贡献人员，供抽屉列表使用。</summary>
    public IReadOnlyList<Contributor> FilteredContributors
    {
        get => _filteredContributors;
        private set
        {
            _filteredContributors = value;
            OnPropertyChanged();
        }
    }

    /// <summary>贡献人员行里叠放展示的头像。</summary>
    public IReadOnlyList<Contributor> TopContributors
    {
        get => _topContributors;
        private set
        {
            _topContributors = value;
            OnPropertyChanged();
        }
    }

    /// <summary>叠放头像后面的余数，例如“+46”；人数不超过叠放上限时为空。</summary>
    public string ExtraContributorsText
    {
        get => _extraContributorsText;
        private set
        {
            if (value == _extraContributorsText) return;
            _extraContributorsText = value;
            OnPropertyChanged();
        }
    }

    public IReadOnlyList<NuGetLicenseInfo> FilteredThirdPartyLibs
    {
        get => _filteredThirdPartyLibs;
        private set
        {
            _filteredThirdPartyLibs = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 根据当前的贡献者缓存与搜索词重新计算列表。贡献者缓存被刷新或替换后需要再调用一次。
    /// </summary>
    public void RefreshContributors()
    {
        var all = SettingsService.Settings.ContributorsCache?.Contributors ?? [];
        TopContributors = all.Take(ContributorStackLimit).ToList();
        ExtraContributorsText = all.Count > ContributorStackLimit ? $"+{all.Count - ContributorStackLimit}" : "";
        var keyword = ContributorSearch.Trim();
        FilteredContributors = keyword.Length == 0
            ? all
            : all.Where(x => (x.Name?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false) ||
                             (x.ContributionText?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
    }

    private void RefreshThirdPartyLibs()
    {
        var keyword = ThirdPartySearch.Trim();
        FilteredThirdPartyLibs = keyword.Length == 0
            ? ThirdPartyLibs
            : ThirdPartyLibs.Where(x => x.PackageId?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false).ToList();
    }
}
