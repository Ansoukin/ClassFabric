using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using ClassIsland.Assets.Localization.Windows.Welcome;
using ClassIsland.Core.Abstractions.Services.Management;
using ClassIsland.Core.Icons;
using ClassIsland.Shared;
using ClassIsland.Shared.Helpers;
using ClassIsland.Shared.Models.Management;
using ClassIsland.ViewModels;

namespace ClassIsland.Views.WelcomePages;

public partial class JoinManagementPage : UserControl, IWelcomePage
{
    public WelcomeViewModel ViewModel { get; set; } = null!;

    private IManagementService ManagementService { get; } = IAppHost.GetService<IManagementService>();

    private ManagementSettings _managementSettings = new();
    private string _configFilePath = "";
    private bool _isConfigLoaded;
    private bool _isWorking;

    public JoinManagementPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_configFilePath) &&
            File.Exists(Services.Management.ManagementService.ManagementPresetPath))
        {
            _configFilePath = Services.Management.ManagementService.ManagementPresetPath;
            BrowseButton.CurrentPath = _configFilePath;
            LoadManagementSettings();
        }
        else
        {
            UpdateUiState();
        }
    }

    private void FileBrowserButton_OnFileSelected(object? sender, EventArgs e)
    {
        _configFilePath = BrowseButton.CurrentPath ?? "";
        LoadManagementSettings();
    }

    private void LoadManagementSettings()
    {
        ErrorInfoBar.IsOpen = false;
        try
        {
            _managementSettings = ConfigureFileHelper.LoadConfig<ManagementSettings>(_configFilePath);
            _isConfigLoaded = true;
            ClassIdentityTextBox.Text = _managementSettings.ClassIdentity ?? "";
        }
        catch (Exception ex)
        {
            _isConfigLoaded = false;
            ErrorInfoBar.Message = ex.Message;
            ErrorInfoBar.IsOpen = true;
        }

        UpdateUiState();
    }

    private void ClassIdentityTextBox_OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        var identity = ClassIdentityTextBox.Text?.Trim() ?? "";
        _managementSettings.ClassIdentity = identity;
        StageDeviceLabel.Text = string.IsNullOrWhiteSpace(identity)
            ? Localization.JoinManagementStageClassroom
            : identity;
    }

    private async void ButtonConnect_OnClick(object? sender, RoutedEventArgs e)
    {
        if (!_isConfigLoaded || _isWorking)
        {
            return;
        }

        _isWorking = true;
        ErrorInfoBar.IsOpen = false;
        UpdateUiState();

        try
        {
            await ManagementService.JoinManagementAsync(_managementSettings);
        }
        catch (Exception ex)
        {
            ErrorInfoBar.Message = ex.Message;
            ErrorInfoBar.IsOpen = true;
        }
        finally
        {
            _isWorking = false;
            UpdateUiState();
        }
    }

    private void UpdateUiState()
    {
        FormPanel.IsEnabled = !_isWorking;
        ConnectProgressBar.IsVisible = _isWorking;
        ConnectButton.IsEnabled = _isConfigLoaded && !_isWorking;

        ConfigPathText.Text = string.IsNullOrWhiteSpace(_configFilePath)
            ? Localization.JoinManagementNoFileSelected
            : Path.GetFileName(_configFilePath);
        ConfigPathText.Opacity = _isConfigLoaded ? 0.94 : 0.65;

        TopologyLinkLine.Classes.Set("ready", _isConfigLoaded);
        LinkStatusBadge.Classes.Set("ready", _isConfigLoaded);
        LinkStatusIcon.Glyph = _isConfigLoaded ? FluentIcons.CheckmarkRegular : FluentIcons.PlugConnectedRegular;

        StepLayout.Caption = GetDefaultCaption();
    }

    private string GetDefaultCaption()
    {
        return _isConfigLoaded
            ? string.Format(Localization.JoinManagementCaptionLoadedFormat, Path.GetFileName(_configFilePath))
            : "";
    }

    private void ConfigSection_OnPointerEntered(object? sender, PointerEventArgs e)
    {
        StepLayout.Caption = GetDefaultCaption();
    }

    private void IdentitySection_OnPointerEntered(object? sender, PointerEventArgs e)
    {
        StepLayout.Caption = Localization.JoinManagementCaptionIdentity;
    }

    private void Section_OnPointerExited(object? sender, PointerEventArgs e)
    {
        StepLayout.Caption = GetDefaultCaption();
    }
}
