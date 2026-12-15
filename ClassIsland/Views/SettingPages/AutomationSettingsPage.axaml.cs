using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using ClassIsland.Assets.Localization.SettingsPage.Automation;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Controls;
using ClassIsland.Core.Controls.Automation;
using ClassIsland.Core.Enums.SettingsWindow;
using ClassIsland.Core.Extensions;
using ClassIsland.Core.Extensions.UI;
using ClassIsland.Core.Helpers.UI;
using ClassIsland.Core.Models.Automation;
using ClassIsland.Core.Models.UI;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Services;
using ClassIsland.Shared;
using ClassIsland.Shared.Helpers;
using ClassIsland.Shared.Models.Automation;
using ClassIsland.ViewModels.SettingsPages;
using CommunityToolkit.Mvvm.Input;
using FluentAvalonia.UI.Controls;
using Workflow = ClassIsland.Core.Models.Automation.Workflow;
namespace ClassIsland.Views.SettingPages;

/// <summary>
///     AutomationSettingsPage.axaml 的交互逻辑
/// </summary>
[FullWidthPage]
[SettingsPageInfo("automation", "自动化", "\ueEF1", "\ueEF0", SettingsPageCategory.Internal)]
public partial class AutomationSettingsPage : SettingsPageBase
{
    public AutomationSettingsPage()
    {
        InitializeComponent();
        DataContext = this;
        PickerOverlay.Delivery = DeliverPick;
        PickerOverlay.ExistingIdsProvider = ProvideExistingIds;
        PickerOverlay.UseClassicMenu = !ViewModel.IsPanelPickerEnabled;
        PickerOverlay.ClassicMenuChanged += (_, _) =>
            ViewModel.IsPanelPickerEnabled = !PickerOverlay.UseClassicMenu;
        // 页面设置项与面板内“切换为经典菜单”双向同步，任一处变化都刷新另一侧。
        ViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AutomationSettingsViewModel.IsPanelPickerEnabled))
            {
                PickerOverlay.UseClassicMenu = !ViewModel.IsPanelPickerEnabled;
            }
        };
    }

    /// <summary>
    /// 选择面板的非定向落地：面板内切到哪个模式，选中项就落到哪个目标。
    /// </summary>
    void DeliverPick(AutomationPickerKind kind, AutomationPickerItem item)
    {
        var workflow = ViewModel.SelectedWorkflow;
        if (workflow == null)
        {
            return;
        }
        if (kind == AutomationPickerKind.Trigger)
        {
            workflow.Triggers.Add(new TriggerSettings { Id = item.Id });
            return;
        }
        if (item.MenuSource != null)
        {
            workflow.ActionSet.ActionItems.Add(AutomationPickerDelivery.CreateActionItem(item.MenuSource));
        }
    }

    IEnumerable<string> ProvideExistingIds(AutomationPickerKind kind)
    {
        var workflow = ViewModel.SelectedWorkflow;
        if (workflow == null)
        {
            return [];
        }
        return kind == AutomationPickerKind.Trigger
            ? workflow.Triggers.Select(t => t.Id)
            : workflow.ActionSet.ActionItems.Select(a => a.Id);
    }

    public AutomationSettingsViewModel ViewModel { get; } = IAppHost.GetService<AutomationSettingsViewModel>();

    [RelayCommand]
    void DeleteWorkflow(Workflow workflow)
    {
        ViewModel.ActionService.InterruptActionSetAsync(workflow.ActionSet);

        var index = ViewModel.AutomationService.Workflows.IndexOf(workflow);
        ViewModel.AutomationService.Workflows.RemoveAt(index);
        ViewModel.SelectedWorkflow =
            ViewModel.AutomationService.Workflows.GetValueOrDefault(index) ??
            ViewModel.AutomationService.Workflows.GetValueOrDefault(index - 1);

        var revertButton = new Button
        {
            Content = Localization.Undo
        };
        var toastMessage = new ToastMessage(string.Format(Localization.DeletedAutomationToastFmt, workflow.ActionSet.Name))
        {
            ActionContent = revertButton,
            Duration = TimeSpan.FromSeconds(10)
        };
        revertButton.Click += (o, args) =>
        {
            ViewModel.AutomationService.Workflows.Insert(Math.Min(index, ViewModel.AutomationService.Workflows.Count),
                workflow);
            ViewModel.SelectedWorkflow = workflow;
            toastMessage.Close();
        };
        this.ShowToast(toastMessage);
    }

    [RelayCommand]
    void DuplicateWorkflow(Workflow workflow)
    {
        var index = ViewModel.AutomationService.Workflows.IndexOf(workflow);
        var copy = ConfigureFileHelper.CopyObject(workflow);
        // 通过 Json 复制，多数属性已处理。
        copy.ActionSet.Guid = Guid.NewGuid();
        ViewModel.AutomationService.Workflows.Insert(index + 1, copy);
        ViewModel.SelectedWorkflow = copy;
    }

    [RelayCommand]
    void OnIsActionSetEnabledToggled(ActionSet actionSet)
    {
        // if (!actionSet.IsEnabled)
        //     ViewModel.ActionService.InterruptActionSetAsync(actionSet);
    }

    [RelayCommand]
    async Task CreateConfig()
    {
        var textBox = new TextBox
        {
            Text = ""
        };
        var dialogResult = await new FAContentDialog
        {
            Title = Localization.CreateConfigDialogTitle,
            DefaultButton = FAContentDialogButton.Primary,
            PrimaryButtonText = Localization.Create,
            SecondaryButtonText = Localization.Cancel,
            Content = new Field
            {
                Content = textBox,
                Label = Localization.ConfigProfileNameLabel,
                Suffix = ".json"
            }
        }.ShowAsyncAuto();

        var createProfileName = textBox.Text;
        var path = Path.Combine(AutomationService.AutomationConfigsFolderPath,
            createProfileName + ".json");
        if (dialogResult != FAContentDialogResult.Primary || File.Exists(path)) return;
        ConfigureFileHelper.SaveConfig(path, new ObservableCollection<Workflow>());
        ViewModel.AutomationService.RefreshConfigs();
        ViewModel.SettingsService.Settings.CurrentAutomationConfig = createProfileName;
    }

    [RelayCommand]
    void AddWorkflow()
    {
        var index = ViewModel.SelectedWorkflow == null
            ? ViewModel.AutomationService.Workflows.Count
            : ViewModel.AutomationService.Workflows.IndexOf(ViewModel.SelectedWorkflow) + 1;
        var workflow = new Workflow
        {
            ActionSet = new ActionSet
            {
                Name = Localization.NewAutomationDefaultName
                // 恢复开关不默认勾选：默认开启会让规则集不再满足时行动停在「已开启」等待恢复，
                // 不了解恢复机制的用户只会看到自动化不生效。
            }
        };
        ViewModel.AutomationService.Workflows.Insert(index, workflow);
        ViewModel.SelectedWorkflow = workflow;
        ViewModel.IsPanelOpened = true;
    }

    void SelectorMain_OnSelected(object sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count == 0)
        {
            ViewModel.IsPanelOpened = false;
            return;
        }

        ViewModel.IsPanelOpened = true;
    }

    void RefreshWorkflows(object? sender, EventArgs eventArgs)
    {
        ViewModel.AutomationService.RefreshConfigs();
    }

    [RelayCommand]
    void OpenConfigFolder()
    {
        PlatformServices.LauncherService.LaunchPath(AutomationService.AutomationConfigsFolderPath);
    }

    [RelayCommand]
    void AgreeAutomationNotice()
    {
        ViewModel.SettingsService.Settings.IsAutomationEnabled = true;
        ViewModel.SettingsService.Settings.IsAutomationWarningVisible = false;
    }
}
