using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using ClassIsland.Assets.Localization.Services.ProfileTransfer;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Abstractions.Controls.ProfileTransferProviders;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Extensions;
using ClassIsland.Core.Helpers.UI;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Services;
using ClassIsland.Shared;
using ClassIsland.Shared.Extensions;
using ClassIsland.Shared.Helpers;
using ClassIsland.Shared.Models.Profile;
using CsesSharp;
using FluentAvalonia.UI.Controls;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Controls.ProfileTransferProviders;

public partial class CsesImportProvider : GenericImportProviderBase
{
    private IProfileService ProfileService { get; } = IAppHost.GetService<IProfileService>();
    
    public CsesImportProvider() : base()
    {
        ImportFileHeader = Localization.CsesFilePathHeader;
        FileTypes =
        [
            new FilePickerFileType(Localization.CsesFileType)
            {
                Patterns = ["*.yml", "*.yaml"]
            }
        ];
    }

    public override async Task<bool> InvokeTransfer()
    {
        try
        {
            var topLevel = TopLevel.GetTopLevel(this) ?? AppBase.Current.GetRootWindow();
            using var file = await PlatformServices.FilePickerService.GetFileAsync(SourceFilePath, topLevel)
                             ?? throw new FileNotFoundException(Localization.CannotOpenSelectedCsesFile, SourceFilePath);
            await using var stream = await file.OpenReadAsync();
            using var reader = new StreamReader(stream);
            var csesProfile = CsesLoader.LoadFromYamlString(await reader.ReadToEndAsync());
            var profile = csesProfile.ToClassIslandObject(ImportType == 0
                ? ProfileService.Profile
                : Services.ProfileService.CreateProfile(true));
            if (ImportType == 1)
            {
                var path = System.IO.Path.Combine(Services.ProfileService.ProfilePath, NewProfileName + ".json");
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
            logger.LogError(exception, "导入 CSES 课表失败");
            this.ShowErrorToast(Localization.ErrorImportCsesFailed, exception);
            return false;
        }
    }
}
