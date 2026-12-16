using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using ClassIsland.Assets.Localization.Services.ProfileTransfer;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Controls.ProfileTransferProviders;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Extensions.UI;
using ClassIsland.Core.Helpers.UI;
using ClassIsland.Helpers.ProfileTransferHelpers;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Services;
using ClassIsland.Shared;
using ClassIsland.Shared.Helpers;
using FluentAvalonia.UI.Controls;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Controls.ProfileTransferProviders;

public class ClassWidgets2ImportProvider : GenericImportProviderBase
{
    private IProfileService ProfileService { get; } = IAppHost.GetService<IProfileService>();
    private SettingsService SettingsService { get; } = IAppHost.GetService<SettingsService>();
    private ILogger<ClassWidgets2ImportProvider> Logger { get; } =
        IAppHost.GetService<ILogger<ClassWidgets2ImportProvider>>();

    public ClassWidgets2ImportProvider()
    {
        ImportFileHeader = Localization.ClassWidgets2FilePathHeader;
        FileTypes =
        [
            new FilePickerFileType(Localization.ClassWidgets2FileType)
            {
                Patterns = ["*.json"]
            }
        ];
    }

    public override async Task<bool> InvokeTransfer()
    {
        try
        {
            var topLevel = TopLevel.GetTopLevel(this) ?? AppBase.Current.GetRootWindow();
            using var file = await PlatformServices.FilePickerService.GetFileAsync(SourceFilePath, topLevel)
                             ?? throw new FileNotFoundException(Localization.CannotOpenSelectedCw2File, SourceFilePath);
            await using var stream = await file.OpenReadAsync();
            var analysis = ClassWidgets2ProfileTransferHelper.Analyze(stream);

            string? targetPath = null;
            if (ImportType == 1)
            {
                if (string.IsNullOrWhiteSpace(NewProfileName))
                {
                    throw new InvalidOperationException(Localization.EnterNewProfileName);
                }
                targetPath = Path.Combine(Services.ProfileService.ProfilePath, NewProfileName + ".json");
                if (File.Exists(targetPath))
                {
                    throw new InvalidOperationException(string.Format(Localization.ProfileAlreadyExistsFmt, targetPath));
                }
            }

            if (analysis.Warnings.Count > 0 && !await ConfirmWarnings(topLevel, analysis))
            {
                return false;
            }

            var profile = ClassWidgets2ProfileTransferHelper.Convert(analysis,
                ImportType == 0 ? ProfileService.Profile : null);
            if (targetPath != null)
            {
                ConfigureFileHelper.SaveConfig(targetPath, profile);
            }

            SynchronizeWeekSettings(analysis);
            if (analysis.Warnings.Count > 0)
            {
                Logger.LogWarning("导入 Class Widgets 2 课表时忽略了不兼容内容：{Summary}", analysis.WarningSummary);
            }

            var settingsMessage = analysis.HasOversizedCycle
                ? Localization.Cw2SyncedOversizedCycle
                : Localization.Cw2SyncedWeekSettings;
            var toastMessage = analysis.IgnoredItemCount > 0
                ? string.Format(Localization.Cw2ImportSuccessWithIgnoredFmt, settingsMessage,
                    string.Format(Localization.Cw2IgnoredItemsFmt, analysis.IgnoredItemCount))
                : string.Format(Localization.Cw2ImportSuccessNoIgnoredFmt, settingsMessage);
            this.ShowSuccessToast(toastMessage);
            return true;
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "导入 Class Widgets 2 课表失败");
            this.ShowErrorToast(Localization.ErrorImportClassWidgets2Failed, exception);
            return false;
        }
    }

    private static async Task<bool> ConfirmWarnings(TopLevel topLevel, Cw2ImportAnalysis analysis)
    {
        var content = new StackPanel
        {
            Spacing = 8,
            MaxWidth = 560,
            Children =
            {
                new TextBlock
                {
                    Text = Localization.Cw2WarningDialogDescription,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                },
                new ScrollViewer
                {
                    MaxHeight = 320,
                    Content = new TextBlock
                    {
                        Text = analysis.WarningSummary,
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap
                    }
                }
            }
        };
        var result = await new FAContentDialog
        {
            Title = Localization.Cw2WarningDialogTitle,
            Content = content,
            PrimaryButtonText = Localization.ContinueImport,
            SecondaryButtonText = Localization.Cancel,
            DefaultButton = FAContentDialogButton.Primary
        }.ShowAsyncAuto(topLevel);
        return result == FAContentDialogResult.Primary;
    }

    private void SynchronizeWeekSettings(Cw2ImportAnalysis analysis)
    {
        SettingsService.Settings.SingleWeekStartTime = analysis.StartDate.ToDateTime(TimeOnly.MinValue);
        if (analysis.HasOversizedCycle)
        {
            return;
        }

        var maxCycle = Math.Max(2, analysis.MaxWeekCycle);
        SettingsService.Settings.MultiWeekRotationMaxCycle = maxCycle;
        SettingsService.Settings.MultiWeekRotationOffset = new ObservableCollection<int>(
            [-1, -1, .. Enumerable.Repeat(0, maxCycle - 1)]);
    }
}
