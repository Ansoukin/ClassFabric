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

public class ClassWidgets1ImportProvider : GenericImportProviderBase
{
    private IProfileService ProfileService { get; } = IAppHost.GetService<IProfileService>();
    
    public ClassWidgets1ImportProvider() : base()
    {
        ImportFileHeader = Localization.ClassWidgets1FilePathHeader;
        FileTypes =
        [
            new FilePickerFileType(Localization.ClassWidgets1FileType)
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
                             ?? throw new FileNotFoundException(Localization.CannotOpenSelectedScheduleFile, SourceFilePath);
            await using var stream = await file.OpenReadAsync();
            var profile = ClassWidgetsProfileTransferHelper.ConvertClassWidgets1ProfileToClassIslandProfile(stream, ImportType == 0 ? ProfileService.Profile : null);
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
            logger.LogError(exception, "导入 Class Widgets 1 课表失败");
            this.ShowErrorToast(Localization.ErrorImportClassWidgets1Failed, exception);
            return false;
        }
    }
}
