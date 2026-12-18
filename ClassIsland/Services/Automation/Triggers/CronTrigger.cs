using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Attributes;
using ClassIsland.Models.Automation.Triggers;
using Microsoft.Extensions.Logging;
using TimeCrontab;

namespace ClassIsland.Services.Automation.Triggers;

[AutomationCategory("课程与时间")]
[TriggerInfo("classisland.cron", "定时触发", "\ue125")]
public class CronTrigger : TriggerBase<CronTriggerSettings>
{
    // Task.Delay 的正常调度误差在毫秒级；超过该容差视为应用内时间发生过跳变
    // （时间偏移调整、NTP 校时、系统时间修改、休眠唤醒），错过的时间点不做补触发。
    private const double OccurrenceToleranceSeconds = 5;

    // Task.Delay 单次上限约为 49.71 天（uint.MaxValue - 1 ms），按 12 小时分段睡眠：
    // 既规避跨月/跨年表达式触发 ArgumentOutOfRangeException，也让长周期调度定期重对齐时间。
    private static readonly TimeSpan MaxDelay = TimeSpan.FromHours(12);

    private CancellationTokenSource? _stopCancellationTokenSource;

    ILogger<CronTrigger> Logger { get; } = App.GetService<ILogger<CronTrigger>>();
    IExactTimeService ExactTimeService { get; } = App.GetService<IExactTimeService>();

    /// <summary>
    /// 按段数选择解析格式：6 段按"秒在前"解释，7 段再带年份，其余走默认五段式。
    /// 触发器与设置面板共用同一入口，保证校验与实际触发行为一致。
    /// </summary>
    public static Crontab ParseCron(string expression)
    {
        var text = expression.Trim();
        var format = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length switch
        {
            6 => CronStringFormat.WithSeconds,
            7 => CronStringFormat.WithSecondsAndYears,
            _ => CronStringFormat.Default
        };
        return Crontab.Parse(text, format);
    }

    public override void Loaded()
    {
        Settings.PropertyChanged += SettingsOnPropertyChanged;
        LoadCron();
    }

    private async Task CronWorkerAsync(Crontab crontab, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var now = ExactTimeService.GetCurrentLocalDateTime();
                var expectedOccurrence = crontab.GetNextOccurrence(now);
                var sleep = expectedOccurrence - now;
                if (expectedOccurrence.Year >= 9999 || sleep <= TimeSpan.Zero)
                {
                    Logger.LogInformation("cron 表达式没有未来的触发时间，已停止调度。");
                    break;
                }

                if (sleep > MaxDelay)
                {
                    await Task.Delay(MaxDelay, cancellationToken);
                    continue;
                }

                await Task.Delay(sleep, cancellationToken);
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                // 时间偏移调整、NTP 校时、系统时间修改都会让应用内时间相对墙钟跳变，
                // 按睡眠时长醒来后实际时刻可能已经偏离预期发生点（时间偏移调整时表现为
                // 新旧两条时间线各触发一次）。偏离预期发生点时不触发，按当前时间重新对齐。
                var after = ExactTimeService.GetCurrentLocalDateTime();
                if (Math.Abs((after - expectedOccurrence).TotalSeconds) <= OccurrenceToleranceSeconds)
                {
                    Dispatcher.UIThread.Invoke(Trigger);
                }
                else
                {
                    Logger.LogInformation("cron 触发前对齐校验未通过（预期 {}，实际 {}），已按当前时间重新对齐", expectedOccurrence, after);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 表达式更新或触发器卸载触发的正常取消，静默退出。
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "cron 定时触发器调度循环发生未预期异常。");
        }
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        LoadCron();
    }

    private void CancelWorker()
    {
        var previous = Interlocked.Exchange(ref _stopCancellationTokenSource, null);
        if (previous == null)
        {
            return;
        }

        try
        {
            previous.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // ignored
        }
        finally
        {
            previous.Dispose();
        }
    }

    private void LoadCron()
    {
        CancelWorker();

        try
        {
            var crontab = ParseCron(Settings.CronExpression);
            var now = ExactTimeService.GetCurrentLocalDateTime();
            var next = crontab.GetNextOccurrence(now);
            if (next.Year >= 9999 || next <= now)
            {
                Logger.LogInformation("cron 表达式解析成功，但没有未来的触发时间，已跳过调度。");
                return;
            }

            Logger.LogInformation("cron 表达式解析成功，下次触发时间：{}", next.ToString("yyyy-MM-dd HH:mm:ss"));
            var cts = new CancellationTokenSource();
            _stopCancellationTokenSource = cts;
            var token = cts.Token;
            _ = Task.Run(() => CronWorkerAsync(crontab, token));
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "cron 表达式解析失败：");
        }
    }

    public override void UnLoaded()
    {
        Settings.PropertyChanged -= SettingsOnPropertyChanged;
        CancelWorker();
    }
}
