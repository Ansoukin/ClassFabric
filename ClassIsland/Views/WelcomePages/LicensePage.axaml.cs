using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using ClassIsland.Assets.Localization.Windows.Welcome;
using ClassIsland.Core.Controls;
using ClassIsland.Core.Extensions;
using ClassIsland.Core.Extensions.UI;
using FluentAvalonia.UI.Controls;

namespace ClassIsland.Views.WelcomePages;

public partial class LicensePage : UserControl
{
    public LicensePage()
    {
        InitializeComponent();
    }

    private async void ButtonShowOssLicense_OnClick(object? sender, RoutedEventArgs e)
    {
var license = await AssetLoader.ReadAllTextAsync(new Uri("avares://ClassIsland/Assets/LICENSE.txt"));
        await new FAContentDialog()
        {
            Title = Localization.OssLicenseDialogTitle,
            Content = new TextBlock()
            {
                Text = license
            },
            PrimaryButtonText = Localization.OssLicenseDialogClose,
            DefaultButton = FAContentDialogButton.Primary
        }.ShowAsyncAuto();
    }

    private void ButtonShowPrivacyLicense_OnClick(object? sender, RoutedEventArgs e)
    {
        var mdReader = new DocumentReaderWindow()
        {
            Source = new Uri("avares://ClassIsland/Assets/Documents/Privacy_.md"),
            Title = Localization.PrivacyPolicyDialogTitle
        }.ShowDialog((TopLevel.GetTopLevel(this) as Window)!);
    }
}
