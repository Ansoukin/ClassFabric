using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using ClassIsland.Assets.Localization.Services.ProfileTransfer;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Controls.ProfileTransferProviders;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Helpers.UI;
using ClassIsland.Helpers.ProfileTransferHelpers;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Services;
using ClassIsland.Shared;
using ClassIsland.Shared.Helpers;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Controls.ProfileTransferProviders;

public class ClassIsland1ImportProvider : GenericImportProviderBase
{
    private IProfileService ProfileService { get; } = IAppHost.GetService<IProfileService>();
    
    public ClassIsland1ImportProvider() : base()
    {
        ImportFileHeader = Localization.ClassIsland1FilePathHeader;
        FileTypes =
        [
            new FilePickerFileType(Localization.ClassIsland1FileType)
            {
                Patterns = ["*.json"]
            }
        ];
        AllowMergeToCurrentProfile = false;
    }
    public override async Task<bool> InvokeTransfer()
    {
        try
        {
            var topLevel = TopLevel.GetTopLevel(this) ?? AppBase.Current.GetRootWindow();
            using var file = await PlatformServices.FilePickerService.GetFileAsync(SourceFilePath, topLevel)
                             ?? throw new FileNotFoundException(Localization.CannotOpenSelectedScheduleFile, SourceFilePath);
            await using var stream = await file.OpenReadAsync();
            var profile = ClassIslandV1ProfileTransferHelper.TransferClassIslandV1ProfileToClassIslandProfile(stream);
            if (ImportType == 1)
            {
                var path = Path.Combine(Services.ProfileService.ProfilePath, NewProfileName + ".json");
                if (File.Exists(path))
                {
                    throw new InvalidOperationException(string.Format(Localization.ProfileAlreadyExistsFmt, path));
                }
                ConfigureFileHelper.SaveConfig(path, profile);
            }

            this.ShowSuccessToast(Localization.ImportSuccess);
            return true;
        }
        catch (Exception exception)
        {
            var logger = IAppHost.GetService<ILogger<CsesImportProvider>>();
            logger.LogError(exception, "导入 ClassIsland 1.x 课表失败");
            this.ShowErrorToast(Localization.ErrorImportClassIsland1Failed, exception);
            return false;
        }
    }
}
