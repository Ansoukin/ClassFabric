using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using ClassIsland.Assets.Localization.Services.ProfileTransfer;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Helpers.UI;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Services;
using ClassIsland.Shared;
using ClassIsland.Shared.Extensions;
using ClassIsland.Shared.Models.Profile;
using ClassIsland.Views;
using CsesSharp;
using FluentAvalonia.UI.Controls;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Helpers.ProfileTransferHelpers;

public class CsesExportHelper
{
    public static async void CsesExportHandler(TopLevel root)
    {
        var profileService = IAppHost.GetService<IProfileService>();
        var warnings = new List<string>();
        foreach (var i in profileService.Profile.ClassPlans)
        {
            if (i.Value.TimeRule.Type != TimeRule.TimeRuleType.Weekly)
            {
                warnings.Add(string.Format(Localization.CsesWarnNonWeeklyFmt, i.Value.Name));
            }
            if (i.Value.TimeRule.WeekCountDivTotal > 2 || i.Value.TimeRule.WeekCountDiv > 2)
            {
                warnings.Add(string.Format(Localization.CsesWarnMultiWeekFmt, i.Value.Name));
            }
            if (i.Value.TimeRule.RestrictsEnableRange)
            {
                warnings.Add(string.Format(Localization.CsesWarnDateLimitedFmt, i.Value.Name));
            }
            if (i.Value.TimeLayout == null)
            {
                warnings.Add(string.Format(Localization.CsesWarnInvalidTimeLayoutFmt, i.Value.Name));
            }
            if (i.Value.IsEnabled == false)
            {
                warnings.Add(string.Format(Localization.CsesWarnNotDefaultEnabledFmt, i.Value.Name));
            }
        }

        if (warnings.Count > 0)
        {
            var r = await ContentDialogHelper.ShowConfirmationDialog(Localization.CsesExportCompatWarningTitle,
                Localization.CsesExportCompatWarningIntro + Environment.NewLine + string.Join(Environment.NewLine, warnings) + Environment.NewLine + Environment.NewLine + Localization.CsesExportCompatWarningQuestion, positiveText: Localization.CsesExportContinueButton);
            if (!r)
            {
                return;
            }
        }

        var filePath = await PlatformServices.FilePickerService.SaveFilePickerAsync(new FilePickerSaveOptions()
        {
            DefaultExtension = ".json",
            FileTypeChoices =
            [
                new FilePickerFileType(Localization.CsesExportFileTypeName)
                {
                    Patterns = ["*.yml", "*.yaml"]
                }
            ]
        }, root);
        if (filePath == null)
        {
            return;
        }

        try
        {
            var csesProfile = profileService.Profile.ToCsesObject();
            using var file = await PlatformServices.FilePickerService.GetFileAsync(filePath, root)
                             ?? throw new FileNotFoundException(Localization.CsesExportCannotOpenFile, filePath);
            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek)
            {
                stream.SetLength(0);
                stream.Position = 0;
            }
            await using (var writer = new StreamWriter(stream, leaveOpen: true))
            {
                await writer.WriteAsync(CsesLoader.SaveToYamlString(csesProfile));
                await writer.FlushAsync();
            }
            var launchPath = PlatformServices.FilePickerService.IsBookmark(filePath)
                ? filePath
                : Path.GetDirectoryName(Path.GetFullPath(filePath)) ?? filePath;
            await PlatformServices.LauncherService.LaunchPath(launchPath);
            root.ShowSuccessToast(string.Format(Localization.CsesExportSuccessToastFmt, filePath));
        }
        catch (Exception exception)
        {
            IAppHost.GetService<ILogger<CsesExportHelper>>().LogError(exception, "无法导出到 CSES 课表");
            root.ShowErrorToast(Localization.CsesExportFailedToast, exception);
        }
    }
}
