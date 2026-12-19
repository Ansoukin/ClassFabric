using System;
using System.ComponentModel;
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
    // 允许低性能设备在触发点瞬时卡顿的容差；超过该窗口视为休眠唤醒或时钟向前跳变，
    // 错过的时间点不补发，直接重新对齐至下一次发生时间。
    private const double OccurrenceToleranceSeconds = 15;

    // 常规 NTP 微小回拨不触发重算，防止触发点附近重复触发；超出则视为时钟倒流并重新对齐。
    private static readonly TimeSpan BackwardJumpTolerance = TimeSpan.FromSeconds(2);

    private Crontab? _crontab;
    private DateTime? _nextOccurrence;
    private DateTime _lastCheckTime;

    ILogger<CronTrigger> Logger { get; } = App.GetService<ILogger<CronTrigger>>();
    IExactTimeService ExactTimeService { get; } = App.GetService<IExactTimeService>();
    ILessonsService LessonsService { get; } = App.GetService<ILessonsService>();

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
        LessonsService.PostMainTimerTicked += LessonsServiceOnPostMainTimerTicked;
        LoadCron();
    }

    private void LessonsServiceOnPostMainTimerTicked(object? sender, EventArgs e)
    {
        var crontab = _crontab;
        if (crontab == null)
        {
            return;
        }

        var now = ExactTimeService.GetCurrentLocalDateTime();
        if (now + BackwardJumpTolerance < _lastCheckTime)
        {
            Logger.LogInformation("检测到时间倒流（{PreviousTime} -> {CurrentTime}），重新对齐 cron 触发时间。",
                _lastCheckTime, now);
            _nextOccurrence = ComputeNextOccurrence(crontab, now, logNoFuture: true);
        }

        _lastCheckTime = now;

        if (_nextOccurrence == null || now < _nextOccurrence.Value)
        {
            return;
        }

        var expectedOccurrence = _nextOccurrence.Value;
        // 先推进到下一次发生点再执行 Trigger()，防止同步异常或重入导致同一时刻重复触发。
        _nextOccurrence = ComputeNextOccurrence(crontab, now, logNoFuture: true);

        var delaySeconds = (now - expectedOccurrence).TotalSeconds;
        if (delaySeconds <= OccurrenceToleranceSeconds)
        {
            Trigger();
        }
        else
        {
            Logger.LogWarning(
                "cron 错过预期触发时间（预期 {Expected}，实际 {Actual}，延迟 {DelaySeconds:F1} 秒，超过 {ToleranceSeconds} 秒容差），已跳过并重新对齐至 {NextOccurrence}。",
                expectedOccurrence, now, delaySeconds, OccurrenceToleranceSeconds, _nextOccurrence);
        }
    }

    private DateTime? ComputeNextOccurrence(Crontab crontab, DateTime now, bool logNoFuture)
    {
        var next = crontab.GetNextOccurrence(now);
        // TimeCrontab 对已过去年份等无未来发生点的表达式返回 9999-12-31 23:59:59 哨兵。
        if (next.Year >= 9999 || next <= now)
        {
            if (logNoFuture)
            {
                Logger.LogWarning("cron 表达式「{Expression}」在 {CurrentTime} 之后没有未来的触发时间，已停止调度。",
                    Settings.CronExpression, now);
            }
            return null;
        }

        return next;
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        LoadCron();
    }

    private void LoadCron()
    {
        _crontab = null;
        _nextOccurrence = null;

        try
        {
            var crontab = ParseCron(Settings.CronExpression);
            var now = ExactTimeService.GetCurrentLocalDateTime();
            _crontab = crontab;
            _lastCheckTime = now;
            _nextOccurrence = ComputeNextOccurrence(crontab, now, logNoFuture: true);

            if (_nextOccurrence != null)
            {
                Logger.LogInformation("cron 表达式解析成功，下次触发时间：{NextOccurrence}",
                    _nextOccurrence.Value.ToString("yyyy-MM-dd HH:mm:ss"));
            }
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "cron 表达式解析失败：");
        }
    }

    public override void UnLoaded()
    {
        Settings.PropertyChanged -= SettingsOnPropertyChanged;
        LessonsService.PostMainTimerTicked -= LessonsServiceOnPostMainTimerTicked;
        _crontab = null;
        _nextOccurrence = null;
    }
}
