using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using ClassIsland.Assets.Localization.Windows.Welcome;

namespace ClassIsland.Views.WelcomePages;

public partial class LicensePage : UserControl
{
    private static readonly Easing EaseSpring = new SplineEasing(0.16, 1.18, 0.3, 1);
    private static readonly Easing EaseFluent = new SplineEasing(0.16, 1, 0.3, 1);

    private CancellationTokenSource? _boxAnimCts;
    private bool _isOpenVisual;

    public LicensePage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private async void OnLoaded(object? sender, RoutedEventArgs e)
    {
        var allAccepted = ComboBoxOssLicense.IsChecked == true && ComboBoxPrivacy.IsChecked == true;
        OpenSourceBox.Classes.Set("accepted", allAccepted);

        if (allAccepted)
        {
            SetClosedImmediate();
            return;
        }

        SetClosedImmediate();
        _boxAnimCts?.Cancel();
        var cts = new CancellationTokenSource();
        _boxAnimCts = cts;

        try
        {
            await Task.Delay(260, cts.Token);
            if (!cts.IsCancellationRequested && IsLoaded)
            {
                await AnimateBoxAsync(open: true, cts.Token);
            }
        }
        catch (TaskCanceledException)
        {
        }
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        _boxAnimCts?.Cancel();
        SetFloatingClasses(false);
    }

    private RotateTransform GetLidRotate()
    {
        if (BoxLid.RenderTransform is RotateTransform r)
        {
            return r;
        }

        var created = new RotateTransform();
        BoxLid.RenderTransform = created;
        return created;
    }

    private TranslateTransform GetCodeTranslate()
    {
        if (CodeSymbolGroup.RenderTransform is TranslateTransform t)
        {
            return t;
        }

        var created = new TranslateTransform();
        CodeSymbolGroup.RenderTransform = created;
        return created;
    }

    private void SetClosedImmediate()
    {
        _isOpenVisual = false;
        SetFloatingClasses(false);
        GetLidRotate().Angle = 0;
        CodeSymbolGroup.Opacity = 0;
        GetCodeTranslate().Y = 22;
        BoxGlow.Opacity = 0;
        Spark1.Opacity = 0;
        Spark2.Opacity = 0;
    }

    private void SetFloatingClasses(bool active)
    {
        CodeSymbolGroup.Classes.Set("floating", active);
        BoxGlow.Classes.Set("floating", active);
        Spark1.Classes.Set("floating", active);
        Spark2.Classes.Set("floating", active);
    }

    private void AgreementCheckBox_OnIsCheckedChanged(object? sender, RoutedEventArgs e)
    {
        UpdateBoxState();
    }

    private async void UpdateBoxState()
    {
        var allAccepted = ComboBoxOssLicense.IsChecked == true && ComboBoxPrivacy.IsChecked == true;
        OpenSourceBox.Classes.Set("accepted", allAccepted);

        if (!IsLoaded)
        {
            return;
        }

        var shouldOpen = !allAccepted;
        if (shouldOpen == _isOpenVisual)
        {
            return;
        }

        _boxAnimCts?.Cancel();
        var cts = new CancellationTokenSource();
        _boxAnimCts = cts;

        try
        {
            await AnimateBoxAsync(open: shouldOpen, cts.Token);
        }
        catch (TaskCanceledException)
        {
        }
    }

    private async Task AnimateBoxAsync(bool open, CancellationToken ct)
    {
        _isOpenVisual = open;
        SetFloatingClasses(false);

        var lidRotate = GetLidRotate();
        var codeTranslate = GetCodeTranslate();
        var targetAngle = open ? -24.0 : 0.0;
        var targetCodeOpacity = open ? 1.0 : 0.0;
        var targetCodeY = open ? 0.0 : 22.0;

        var lidAnim = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(open ? 520 : 360),
            Easing = open ? EaseSpring : EaseFluent,
            FillMode = FillMode.Both,
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(RotateTransform.AngleProperty, lidRotate.Angle) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(RotateTransform.AngleProperty, targetAngle) } }
            }
        };

        var codeAnim = new Animation
        {
            Delay = TimeSpan.FromMilliseconds(open ? 90 : 0),
            Duration = TimeSpan.FromMilliseconds(open ? 420 : 240),
            Easing = EaseFluent,
            FillMode = FillMode.Both,
            Children =
            {
                new KeyFrame
                {
                    Cue = new Cue(0),
                    Setters =
                    {
                        new Setter(OpacityProperty, CodeSymbolGroup.Opacity),
                        new Setter(TranslateTransform.YProperty, codeTranslate.Y)
                    }
                },
                new KeyFrame
                {
                    Cue = new Cue(1),
                    Setters =
                    {
                        new Setter(OpacityProperty, targetCodeOpacity),
                        new Setter(TranslateTransform.YProperty, targetCodeY)
                    }
                }
            }
        };

        await Task.WhenAll(
            lidAnim.RunAsync(BoxLid, ct),
            codeAnim.RunAsync(CodeSymbolGroup, ct));

        if (!ct.IsCancellationRequested)
        {
            lidRotate.Angle = targetAngle;
            CodeSymbolGroup.Opacity = targetCodeOpacity;
            codeTranslate.Y = targetCodeY;
            if (!open)
            {
                BoxGlow.Opacity = 0;
                Spark1.Opacity = 0;
                Spark2.Opacity = 0;
            }
            SetFloatingClasses(open);
        }
    }

    private async void ButtonShowOssLicense_OnClick(object? sender, RoutedEventArgs e)
    {
        var welcomeWindow = this.FindAncestorOfType<WelcomeWindow>();
        if (welcomeWindow == null)
        {
            return;
        }

        await welcomeWindow.OpenDocumentSheetAsync(
            Localization.OssLicenseDialogTitle,
            new Uri("avares://ClassIsland/Assets/LICENSE.txt"),
            isMarkdown: false,
            onAccept: () =>
            {
                ComboBoxOssLicense.IsChecked = true;
                UpdateBoxState();
            });
    }

    private async void ButtonShowPrivacyLicense_OnClick(object? sender, RoutedEventArgs e)
    {
        var welcomeWindow = this.FindAncestorOfType<WelcomeWindow>();
        if (welcomeWindow == null)
        {
            return;
        }

        await welcomeWindow.OpenDocumentSheetAsync(
            Localization.PrivacyPolicyDialogTitle,
            new Uri("avares://ClassIsland/Assets/Documents/Privacy_.md"),
            isMarkdown: true,
            onAccept: () =>
            {
                ComboBoxPrivacy.IsChecked = true;
                UpdateBoxState();
            });
    }

    private void ButtonOfficialRelease_OnClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://github.com/Ansoukin/ClassFabric/releases")
            {
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore shell open failure on restricted systems.
        }
    }
}
