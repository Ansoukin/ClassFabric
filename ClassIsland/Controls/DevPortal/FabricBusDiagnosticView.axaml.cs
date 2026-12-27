using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ClassIsland.Shared;
using ClassIsland.ViewModels.DevPortal;

namespace ClassIsland.Controls.DevPortal;

/// <summary>
/// DevPortal 中承载 Fabric Bus 诊断、交互调试台与通信记录的独立控件。
/// </summary>
public partial class FabricBusDiagnosticView : UserControl
{
    private readonly DispatcherTimer _autoRefreshTimer;
    private CancellationTokenSource? _feedbackCts;

    public FabricBusDiagnosticViewModel ViewModel { get; }

    public FabricBusDiagnosticView()
    {
        ViewModel = IAppHost.GetService<FabricBusDiagnosticViewModel>();
        DataContext = ViewModel;
        InitializeComponent();

        _autoRefreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _autoRefreshTimer.Tick += OnAutoRefreshTick;

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        ViewModel.Refresh();
        _autoRefreshTimer.Start();
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        _autoRefreshTimer.Stop();
        _feedbackCts?.Cancel();
        _feedbackCts?.Dispose();
        _feedbackCts = null;
    }

    private void OnAutoRefreshTick(object? sender, EventArgs e)
    {
        if (ViewModel.AutoRefreshEnabled)
        {
            ViewModel.Refresh();
        }
    }

    private async void CopyEndpointButton_OnClick(object? sender, RoutedEventArgs e)
    {
        var clipboard = TopLevel.GetTopLevel(RootGrid)?.Clipboard;
        if (clipboard is not null && !string.IsNullOrWhiteSpace(ViewModel.EndpointName))
        {
            await clipboard.SetTextAsync(ViewModel.EndpointName);
            ShowCopyFeedback("已复制端点名");
        }
    }

    private async void CopyTracesButton_OnClick(object? sender, RoutedEventArgs e)
    {
        var clipboard = TopLevel.GetTopLevel(RootGrid)?.Clipboard;
        if (clipboard is not null)
        {
            var text = ViewModel.BuildAllTracesCopyText();
            await clipboard.SetTextAsync(string.IsNullOrEmpty(text) ? "(空)" : text);
            ShowCopyFeedback("已复制当前列表");
        }
    }

    private async void TraceRow_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(RootGrid).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (sender is Control { DataContext: FabricBusWireTraceDisplayItem item })
        {
            var clipboard = TopLevel.GetTopLevel(RootGrid)?.Clipboard;
            if (clipboard is not null)
            {
                await clipboard.SetTextAsync(item.CopyLine);
                ShowCopyFeedback(item.IsError ? "已复制错误记录" : "已复制该条记录");
            }
        }
    }

    private void ShowCopyFeedback(string message)
    {
        _feedbackCts?.Cancel();
        _feedbackCts?.Dispose();
        var cts = new CancellationTokenSource();
        _feedbackCts = cts;
        ViewModel.CopyFeedbackText = message;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(1800, cts.Token).ConfigureAwait(false);
                Dispatcher.UIThread.Post(() =>
                {
                    if (!cts.IsCancellationRequested)
                    {
                        ViewModel.CopyFeedbackText = string.Empty;
                    }
                });
            }
            catch (OperationCanceledException)
            {
                // 被新的复制提示覆盖，直接忽略。
            }
        });
    }
}
