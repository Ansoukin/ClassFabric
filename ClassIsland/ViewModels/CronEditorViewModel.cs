using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Controls.Selection;
using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Models.Automation.Triggers;
using ClassIsland.Services.Automation.Triggers;
using CommunityToolkit.Mvvm.ComponentModel;
using TimeCrontab;

namespace ClassIsland.ViewModels;

/// <summary>常用值胶囊：数值 + 显示文案。</summary>
public record Chip(int Value, string Label);

/// <summary>预览卡片：日期、时刻与相对时间三行。</summary>
public record NextItem(string Date, string Time, string Relative, bool IsFirst);

/// <summary>快捷配置快照。Mode：0 每隔几分钟 / 1 每小时 / 2 每天 / 3 每周 / 4 每年。</summary>
public record Quick(int Mode, int Minute = 0, int Hour = 0, int N = 1, int[]? Days = null, int Month = 1, int Day = 1);

/// <summary>手动模式逐段解释条目：段名、原文、含义、是否出错。</summary>
public record CronFieldPart(string Label, string Raw, string Meaning, bool IsBad);

/// <summary>
/// 定时触发器编辑器的状态与映射。构造期即完成初始化，实例永不为 null；
/// 任何状态变化都通过 <see cref="Raise"/> 全量通知，避免遗漏派生属性。
/// 写入约束：只有能通过 ParseCron 的表达式才写进 Settings.CronExpression，
/// 打开面板时只读取不写回。
/// </summary>
public class CronEditorViewModel : ObservableObject
{
    private readonly IExactTimeService _clock = App.GetService<IExactTimeService>();
    private CronTriggerSettings? _settings;
    private bool _loading;
    private string _opened = "", _draft = "";
    private string? _undo;
    private int _mode, _month = 8, _dayIndex;
    private decimal? _interval = 15, _minute = 0;
    private TimeSpan? _time = new TimeSpan(8, 0, 0);
    private List<int> _days = [1, 2, 3, 4, 5];

    public IReadOnlyList<Chip> MinutePresets { get; } =
        new[] { 1, 5, 10, 15, 20, 30 }.Select(x => new Chip(x, $"{x} 分钟")).ToList();
    public IReadOnlyList<Chip> HourPresets { get; } =
        [new(0, "整点"), new(15, "15 分"), new(30, "30 分"), new(45, "45 分")];
    public IReadOnlyList<Chip> WeekDays { get; } = [new(1, "一"), new(2, "二"), new(3, "三"), new(4, "四"), new(5, "五"), new(6, "六"), new(0, "日")];
    public SelectionModel<Chip> DaySelection { get; }

    public CronEditorViewModel()
    {
        DaySelection = new SelectionModel<Chip>(WeekDays) { SingleSelect = false };
        SetDays(_days);
        DaySelection.SelectionChanged += (_, _) =>
        {
            if (_loading)
                return;
            var now = DaySelection.SelectedItems.Select(x => x!.Value).ToList();
            // 至少保留一天：清空选择时把上一次的选择恢复回来。
            if (now.Count == 0)
            {
                Dispatcher.UIThread.Post(() => SetDays(_days));
                return;
            }
            _days = now;
            Edited();
        };
    }

    // ---- 可编辑属性 ----
    public int Mode
    {
        get => _mode;
        set
        {
            if (value >= 0 && SetProperty(ref _mode, value))
                Edited();
        }
    }

    public decimal? Interval
    {
        get => _interval;
        set
        {
            if (SetProperty(ref _interval, value))
                Edited();
        }
    }

    public decimal? MinuteOfHour
    {
        get => _minute;
        set
        {
            if (SetProperty(ref _minute, value))
                Edited();
        }
    }

    public TimeSpan? Time
    {
        get => _time;
        set
        {
            if (SetProperty(ref _time, value))
                Edited();
        }
    }

    public Chip? MinutePreset
    {
        get => MinutePresets.FirstOrDefault(x => x.Value == _interval);
        set
        {
            if (value != null)
                Interval = value.Value;
        }
    }

    public Chip? HourPreset
    {
        get => HourPresets.FirstOrDefault(x => x.Value == _minute);
        set
        {
            if (value != null)
                MinuteOfHour = value.Value;
        }
    }

    public int MonthIndex
    {
        get => _month;
        set
        {
            if (value < 0 || value == _month)
                return;
            _month = value;
            // 换月后日期可能超出当月天数（如 1 月 31 日切到 2 月），钳到月末。
            _dayIndex = Math.Min(_dayIndex, DaysOf(value + 1).Count - 1);
            OnPropertyChanged();
            Edited();
        }
    }

    public int DayIndex
    {
        get => _dayIndex;
        set
        {
            if (value >= 0 && SetProperty(ref _dayIndex, value))
                Edited();
        }
    }

    /// <summary>手动模式的表达式输入。每次变化即校验，只有通过校验才写入设置。</summary>
    public string Draft
    {
        get => _draft;
        set
        {
            if (!SetProperty(ref _draft, value ?? "") || _loading || _settings == null)
                return;
            PendingReplace = false;
            if (TryParse(_draft, out _))
            {
                _settings.CronExpression = _draft;
                ErrorText = "";
            }
            else
            {
                // 权威判定失败的英文异常不给用户看，按段中文自检定位到"第 N 段「时」…"。
                var (reason, _) = ValidateSegments(_draft);
                ErrorText = "表达式无效：" + (reason ?? "这种写法无法识别");
                if (TryParse(_settings.CronExpression, out _))
                    ErrorText += Environment.NewLine + "仍按上一次有效配置运行：" + Sentence(_settings.CronExpression);
                else
                    ErrorText += Environment.NewLine + "修正之前这个触发器不会触发";
            }
            Refresh();
            Raise();
        }
    }

    // ---- 只读显示 ----
    public bool IsManual { get; private set; }
    public bool IsExpanded { get; private set; }
    public bool PendingReplace { get; private set; }

    /// <summary>校验错误信息（内部状态，供 Summary 判定与无效态文案复用）。</summary>
    private string ErrorText { get; set; } = "";
    private bool HasError => ErrorText.Length > 0;
    public bool ShowMinute => !IsManual && _mode == 0;
    public bool ShowHour => !IsManual && _mode == 1;
    public bool ShowTime => !IsManual && _mode >= 2;
    public bool ShowWeek => !IsManual && _mode == 3;
    public bool ShowYear => !IsManual && _mode == 4;
    public bool IsUneven => ShowMinute && _interval is > 0 && 60 % (int)_interval.Value != 0;

    /// <summary>重新计数提示（含末次触发分与下次间隔）。</summary>
    public string MinuteResetsWarning
    {
        get
        {
            if (_interval is not { } n || n <= 0)
                return "";
            var last = Math.Floor(59 / n) * n;
            return $"每个整点会重新计数。:{last:00} 之后的下一次是 :00，只隔 {60 - last} 分钟。";
        }
    }
    public bool IsLeapDay => ShowYear && _month == 1 && _dayIndex == 28;
    public string Expression => _settings?.CronExpression ?? "";

    /// <summary>当前生效表达式：草稿校验通过用草稿，否则用 Settings 上的值。</summary>
    public string EffectiveExpression => TryParse(_draft, out _) ? _draft : Expression;

    public string Headline
    {
        get
        {
            var expr = EffectiveExpression;
            return TryRead(expr, out var q)
                ? Describe(q) + (q.Mode <= 1 ? (q.Mode == 0 ? "触发一次" : "触发") : " 触发")
                : Sentence(expr);
        }
    }

    public string Summary => HasError ? "表达式无效" : TryRead(Expression, out var q) ? Describe(q) : ShortSentence(Expression);

    /// <summary>摘要短句：去掉"触发"尾缀。</summary>
    private static string ShortSentence(string expression) =>
        Sentence(expression).Replace("触发一次", "").Replace("触发", "").TrimEnd();

    public IReadOnlyList<NextItem> Next { get; private set; } = [];
    public bool HasPreview => Next.Count > 0;
    public string NextText { get; private set; } = "";

    /// <summary>无效态的醒目大字（含原因与上一次有效配置的运行说明）。</summary>
    public string InvalidHeadline { get; private set; } = "";

    /// <summary>无效态下"仍按上一次有效配置运行"或"修正之前不会触发"的说明行。</summary>
    public string InvalidHint { get; private set; } = "";

    // 可见性用真实 bool：空字符串的 .Length 非 null，IsNotNull 转换器判不出"无内容"。
    public bool HasInvalidHeadline => InvalidHeadline.Length > 0;
    public bool HasInvalidHint => InvalidHint.Length > 0;
    public bool HasNextText => NextText.Length > 0;

    /// <summary>预览区标题：正常态与回退态文案不同。</summary>
    public string PreviewTitle { get; private set; } = "接下来 3 次触发";

    /// <summary>手动模式日与周同时限定时的提醒（快捷模板表达不了这种写法）。</summary>
    public bool HasDayWeekBoth
    {
        get
        {
            var fields = _draft.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length is not (5 or 6 or 7))
                return false;
            // 6/7 段时日段在第 4、周段在第 5 位；日与周都写了具体值时提醒"且"关系。
            var dom = fields.Length == 5 ? 2 : 3;
            return fields[dom] is not ("*" or "?") && fields[dom + 1] is not ("*" or "?");
        }
    }

    /// <summary>确认框文案：快捷配置无法表示当前草稿时，告知替换后将变成什么。</summary>
    public string PendingReplaceText =>
        $"快捷配置无法表示当前内容。继续会改为「{Describe(new Quick(_mode, (int)(_minute ?? 0), (_time ?? new TimeSpan(8, 0, 0)).Hours, (int)(_interval ?? 1), _days.ToArray(), _month + 1, _dayIndex + 1))}」。";

    public string ManualText => IsManual ? "返回快捷配置" : "手动编辑表达式";

    /// <summary>手动模式切换按钮的图标字符：手动态为齿轮（设置），快捷态为代码。</summary>
    public string ManualToggleIcon => char.ConvertFromUtf32(IsManual ? 0xEF27 : 0xE508);

    private bool _headerFallbackVisible = true;

    /// <summary>宿主头部槽位未接管摘要时的兜底显示开关，由控件回写。</summary>
    public bool HeaderFallbackVisible
    {
        get => _headerFallbackVisible;
        set
        {
            if (_headerFallbackVisible == value)
                return;
            _headerFallbackVisible = value;
            OnPropertyChanged();
        }
    }
    public bool CanUndo => _undo != null;

    /// <summary>还原修改按钮：仅在有改动且不在撤销态时显示，与撤销替换互斥。</summary>
    public bool CanRevertDirty =>
        _settings != null && _undo == null &&
        (Expression != _opened || (IsManual && _draft != _opened));

    // ---- 操作 ----
    /// <summary>绑定设置对象。控件在进入可视树后调用一次即可，重复调用只刷新预览。</summary>
    public void Attach(CronTriggerSettings s)
    {
        if (ReferenceEquals(_settings, s))
        {
            Tick();
            return;
        }
        _settings = s;
        _opened = s.CronExpression;
        _undo = null;
        Load(_opened);
    }

    public void ToggleExpanded()
    {
        IsExpanded = !IsExpanded;
        _loading = true;
        Raise();
        _loading = false;
    }

    /// <summary>快捷配置与手动编辑之间切换：表达式可识别时回填快捷控件，否则请求用户确认替换。</summary>
    public void ToggleManual()
    {
        if (_settings == null)
            return;
        _loading = true;
        if (!IsManual)
        {
            _draft = Expression;
            IsManual = true;
        }
        else if (TryParse(_draft, out _) && TryRead(_draft, out var q))
        {
            IsManual = false;
            PendingReplace = false;
            Fill(q);
        }
        else
        {
            PendingReplace = true;
        }
        Raise();
        _loading = false;
    }

    public void Replace()
    {
        _undo = Expression;
        IsManual = false;
        PendingReplace = false;
        // 用户手写的表达式不可识别时，尽量把它的时间成分带进快捷参数，
        // 避免"改用快捷配置"后跳回记忆里的默认值（如每分钟）。
        var fields = _draft.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length is 5 or 6 or 7)
        {
            var hour = fields[fields.Length - 4];
            var minute = fields[fields.Length - 5];
            if (int.TryParse(hour, out var h) && h is >= 0 and <= 23 &&
                int.TryParse(minute, out var m) && m is >= 0 and <= 59)
                _time = new TimeSpan(h, m, 0);
        }
        Edited();
    }

    public void Keep()
    {
        PendingReplace = false;
        Raise();
    }

    public void Revert()
    {
        if (_settings == null)
            return;
        _settings.CronExpression = _opened;
        _undo = null;
        Load(_opened);
    }

    public void Undo()
    {
        if (_settings == null || _undo == null)
            return;
        var v = _undo;
        _undo = null;
        _settings.CronExpression = v;
        Load(v);
    }

    public void QuickDays(string tag)
    {
        _days = tag.Select(c => c - '0').ToList();
        SetDays(_days);
        Edited();
    }

    /// <summary>定时刷新预览（相对时间会随时间流逝变化）。</summary>
    public void Tick()
    {
        Refresh();
        OnPropertyChanged(nameof(Next));
        OnPropertyChanged(nameof(HasPreview));
        OnPropertyChanged(nameof(NextText));
        OnPropertyChanged(nameof(HasNextText));
        OnPropertyChanged(nameof(InvalidHeadline));
        OnPropertyChanged(nameof(HasInvalidHeadline));
        OnPropertyChanged(nameof(InvalidHint));
        OnPropertyChanged(nameof(HasInvalidHint));
        OnPropertyChanged(nameof(PreviewTitle));
    }

    // ---- 内部 ----
    /// <summary>全量通知：状态变化后把全部派生属性推给界面。</summary>
    private void Raise() => OnPropertyChanged(string.Empty);

    private void Load(string expr)
    {
        _loading = true; // 加载期间禁止回写
        _draft = expr;
        PendingReplace = false;
        var ok = TryParse(expr, out _);
        if (ok)
        {
            ErrorText = "";
        }
        else
        {
            var (reason, _) = ValidateSegments(expr);
            ErrorText = "表达式无效：" + (reason ?? "这种写法无法识别") + Environment.NewLine + "修正之前这个触发器不会触发";
        }
        if (ok && TryRead(expr, out var q))
        {
            IsManual = false;
            Fill(q);
        }
        else
        {
            IsManual = true;
        }
        Refresh();
        Raise();
        _loading = false;
    }

    private void Fill(Quick q)
    {
        _mode = q.Mode;
        if (q.Mode == 0)
            _interval = q.N;
        if (q.Mode == 1)
            _minute = q.Minute;
        if (q.Mode >= 2)
            _time = new TimeSpan(q.Hour, q.Minute, 0);
        if (q.Mode == 3)
        {
            _days = q.Days!.ToList();
            SetDays(_days);
        }
        if (q.Mode == 4)
        {
            _month = q.Month - 1;
            _dayIndex = q.Day - 1;
        }
    }

    private void SetDays(List<int> days)
    {
        var old = _loading;
        _loading = true;
        DaySelection.Clear();
        for (var i = 0; i < WeekDays.Count; i++)
        {
            if (days.Contains(WeekDays[i].Value))
                DaySelection.Select(i);
        }
        _loading = old;
    }

    private void Edited()
    {
        if (_loading || _settings == null || IsManual)
            return;
        var t = _time ?? new TimeSpan(8, 0, 0);
        string? e = _mode switch
        {
            0 => _interval is { } n ? (n <= 1 ? "* * * * *" : $"*/{(int)n} * * * *") : null,
            1 => _minute is { } m ? $"{(int)m} * * * *" : null,
            2 => $"{t.Minutes} {t.Hours} * * *",
            3 => $"{t.Minutes} {t.Hours} * * {string.Join(",", _days.OrderBy(Order))}",
            _ => $"{t.Minutes} {t.Hours} {_dayIndex + 1} {_month + 1} *"
        };
        if (e != null)
        {
            _settings.CronExpression = e;
            _draft = e;
            ErrorText = "";
        }
        Refresh();
        Raise();
    }

    private void Refresh()
    {
        var now = _clock.GetCurrentLocalDateTime();
        // 展示与校验以草稿为准：手输无效时表达式不写回 Settings，只看 Expression 会漏报。
        var shown = IsManual ? _draft : Expression;
        var previewBase = TryParse(shown, out _) ? shown : _opened;
        var list = new List<DateTime>();
        if (TryParse(previewBase, out var cron))
        {
            try
            {
                var t = now;
                for (var i = 0; i < 3; i++)
                {
                    var n = cron!.GetNextOccurrence(t);
                    if (n <= t || n.Year >= 9999)
                        break;
                    list.Add(t = n);
                }
            }
            catch (Exception)
            {
                // 稀疏表达式（如 2 月 30 日）库内部可能溢出，视为无预览。
            }
        }
        var items = list.Select((x, i) => new NextItem(x.ToString("M月d日 ddd", new CultureInfo("zh-CN")),
            x.ToString(x.Second == 0 ? "HH:mm" : "HH:mm:ss"), RelativeText(x - now), i == 0)).ToList();
        if (!items.SequenceEqual(Next))
            Next = items;
        // 无效态拆两处展示：红色大字报原因，其下 hint 说明现在靠什么跑。
        if (!TryParse(shown, out _))
        {
            var (reason, _) = ValidateSegments(shown);
            InvalidHeadline = "表达式无效：" + (reason ?? "这种写法无法识别");
            InvalidHint = TryParse(_opened, out _)
                ? "仍按上一次有效配置运行：" + Sentence(_opened)
                : "修正之前，这个触发器不会触发。";
            // 预览标题说明现在展示的是回退表达式的触发时间。
            PreviewTitle = TryParse(_opened, out _) ? "上一次有效配置的接下来 3 次触发" : "接下来 3 次触发";
        }
        else
        {
            InvalidHeadline = "";
            InvalidHint = "";
            PreviewTitle = "接下来 3 次触发";
        }
        if (list.Count == 0)
        {
            NextText = "";
            return;
        }
        var d = list[0] - now;
        var left = d.TotalDays >= 1 ? $"{(int)d.TotalDays} 天" : d.TotalHours >= 1 ? $"{(int)d.TotalHours} 小时 {d.Minutes} 分"
            : d.TotalMinutes >= 1 ? $"{d.Minutes} 分钟" : $"{d.Seconds} 秒";
        NextText = $"下次触发：{list[0]:M月d日 HH:mm}（{left}后）";
    }

    /// <summary>距下一次触发的相对时间（预览卡第三行）。</summary>
    private static string RelativeText(TimeSpan d) =>
        d.TotalSeconds < 60 ? $"{Math.Max(1, (int)Math.Round(d.TotalSeconds))} 秒后"
        : d.TotalMinutes < 60 ? $"{Math.Ceiling(d.TotalMinutes)} 分钟后"
        : d.TotalHours < 24 ? $"约 {Math.Round(d.TotalHours)} 小时后"
        : $"{(int)Math.Round(d.TotalDays)} 天后";

    private static bool TryParse(string e, out Crontab? c)
    {
        try
        {
            c = CronTrigger.ParseCron(e);
            return true;
        }
        catch (Exception)
        {
            c = null;
            return false;
        }
    }

    private static List<int> DaysOf(int month) => Enumerable.Range(1, DateTime.DaysInMonth(2024, month)).ToList();

    // ---- 段名与取值范围（逐段解释、错误定位共用）----
    private static readonly (string Key, string Label, int Lo, int Hi)[] FieldDefs =
    [
        ("s", "秒", 0, 59),
        ("m", "分", 0, 59),
        ("h", "时", 0, 23),
        ("dom", "日", 1, 31),
        ("mon", "月", 1, 12),
        ("dow", "周", 0, 7),
        ("y", "年", 1970, 2999),
    ];

    private static string[]? FieldKeysOf(int count) => count switch
    {
        5 => ["m", "h", "dom", "mon", "dow"],
        6 => ["s", "m", "h", "dom", "mon", "dow"],
        7 => ["s", "m", "h", "dom", "mon", "dow", "y"],
        _ => null,
    };

    private static (string Key, string Label, int Lo, int Hi) FieldDef(string key) =>
        FieldDefs.First(f => f.Key == key);

    /// <summary>读字段里的一个数字或名称（星期/月份支持英文缩写）。</summary>
    private static bool ReadFieldValue(string token, string key, out int value)
    {
        value = 0;
        token = token.ToUpperInvariant();
        if (key == "dow")
        {
            var i = Array.IndexOf(FieldDefs, FieldDefs.First(f => f.Key == "dow"));
            var names = new[] { "SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT" };
            var di = Array.IndexOf(names, token);
            if (di >= 0)
            {
                value = di;
                return true;
            }
        }
        if (key == "mon")
        {
            var names = new[] { "JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC" };
            var mi = Array.IndexOf(names, token);
            if (mi >= 0)
            {
                value = mi + 1;
                return true;
            }
        }
        return int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>单字段中文检查：范围、步长、范围横线、? 位置。返回 null 表示这段没问题。</summary>
    private static string? CheckField(string field, string key)
    {
        var (_, _, lo, hi) = FieldDef(key);
        foreach (var item in field.Split(','))
        {
            if (item == "?")
            {
                if (key is not ("dom" or "dow"))
                    return "「?」只能用在日或周";
                continue;
            }
            var parts = item.Split('/');
            if (parts.Length > 2 || (parts.Length == 2 && !int.TryParse(parts[1], out var step)))
                return "步长必须是正整数";
            var rangePart = parts[0];
            if (rangePart == "*")
                continue;
            var tokens = rangePart.Split('-');
            if (tokens.Length > 2)
                return "范围写法有误";
            if (!ReadFieldValue(tokens[0], key, out var a))
                return $"「{tokens[0]}」无法识别";
            if (a < lo || a > hi)
                return $"{a} 超出范围 {lo}-{hi}";
            if (tokens.Length == 2)
            {
                if (!ReadFieldValue(tokens[1], key, out var b))
                    return $"「{tokens[1]}」无法识别";
                if (b < lo || b > hi)
                    return $"{b} 超出范围 {lo}-{hi}";
                if (b < a)
                    return "范围起点大于终点";
            }
        }
        return null;
    }

    /// <summary>按段做中文检查并定位出错段（TimeCrontab 的异常是英文技术信息，不直接给用户）。</summary>
    private (string? Error, int BadSegment) ValidateSegments(string expression)
    {
        var text = expression.Trim();
        if (text.Length == 0)
            return ("还没有填写内容", -1);
        if (text[0] == '@')
            return (MacroNames.Contains(text) ? null : $"没有「{text}」这个快捷写法", -1);
        var fields = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var keys = FieldKeysOf(fields.Length);
        if (keys is null)
            return ($"需要 5 段（分 时 日 月 周），现在是 {fields.Length} 段", -1);
        for (var i = 0; i < fields.Length; i++)
        {
            var err = CheckField(fields[i], keys[i]);
            if (err is not null)
                return ($"第 {i + 1} 段「{FieldDef(keys[i]).Label}」{err}", i);
        }
        return (null, -1);
    }

    private static readonly string[] MacroNames =
    [
        "@minutely", "@hourly", "@daily", "@weekly", "@monthly", "@yearly", "@weekdays", "@weekends", "@secondly"
    ];

    /// <summary>手动模式逐段解释条目；宏写法不拆段。</summary>
    public IReadOnlyList<CronFieldPart> ManualParts
    {
        get
        {
            var text = _draft.Trim();
            if (text.Length == 0 || text[0] == '@')
                return [];
            var fields = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var keys = FieldKeysOf(fields.Length);
            if (keys is null)
                return [];
            var (_, bad) = ValidateSegments(text);
            var parts = new List<CronFieldPart>(fields.Length);
            for (var i = 0; i < fields.Length; i++)
            {
                var meaning = i == bad ? "需修改" : FieldText(fields[i], keys[i]);
                parts.Add(new CronFieldPart(FieldDef(keys[i]).Label, fields[i], meaning, i == bad));
            }
            return parts;
        }
    }
    private static int Order(int d) => d == 0 ? 7 : d;

    private static bool Num(string s, int a, int b, out int v) =>
        int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out v) && v >= a && v <= b;

    /// <summary>把 5 段表达式识别为快捷配置；无法识别（含宏以外的复杂写法）返回 false。</summary>
    public static bool TryRead(string expr, out Quick q)
    {
        q = new Quick(0);
        var text = expr.Trim();
        text = text.ToLowerInvariant() switch
        {
            "@minutely" => "* * * * *", "@hourly" => "0 * * * *", "@daily" => "0 0 * * *", "@weekly" => "0 0 * * 0",
            "@monthly" => "0 0 1 * *", "@yearly" => "0 0 1 1 *", "@weekdays" => "0 0 * * 1-5", "@weekends" => "0 0 * * 0,6",
            _ => text
        };
        var p = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => x == "?" ? "*" : x).ToArray();
        if (p.Length != 5)
            return false;
        string min = p[0], hour = p[1], day = p[2], mon = p[3], week = p[4];
        if (hour == "*" && day == "*" && mon == "*" && week == "*")
        {
            if (min == "*")
                return true;
            if ((min.StartsWith("*/") || min.StartsWith("0/")) && Num(min[2..], 1, 59, out var n))
            {
                q = new Quick(0, N: n);
                return true;
            }
            if (Num(min, 0, 59, out var m))
            {
                q = new Quick(1, m);
                return true;
            }
            return false;
        }
        if (!Num(min, 0, 59, out var mi) || !Num(hour, 0, 23, out var h))
            return false;
        if (day == "*" && mon == "*")
        {
            if (week == "*")
            {
                q = new Quick(2, mi, h);
                return true;
            }
            var days = ReadWeek(week);
            if (days == null)
                return false;
            q = new Quick(3, mi, h, Days: days);
            return true;
        }
        string[] months = ["JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC"];
        var mo = Array.IndexOf(months, mon.ToUpperInvariant()) + 1;
        if (mo == 0 && !Num(mon, 1, 12, out mo))
            return false;
        if (week != "*" || !Num(day, 1, 31, out var dd) || dd > DateTime.DaysInMonth(2024, mo))
            return false;
        q = new Quick(4, mi, h, Month: mo, Day: dd);
        return true;
    }

    private static int[]? ReadWeek(string s)
    {
        string[] names = ["SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT"];
        int One(string x)
        {
            var i = Array.IndexOf(names, x.ToUpperInvariant());
            return i >= 0 ? i : Num(x, 0, 7, out var v) ? v : -1;
        }
        var set = new HashSet<int>();
        foreach (var part in s.Split(','))
        {
            var r = part.Split('-');
            if (r.Length > 2)
                return null;
            int a = One(r[0]), b = r.Length == 2 ? One(r[1]) : a;
            if (a < 0 || b < a)
                return null;
            for (var i = a; i <= b; i++)
                set.Add(i % 7);
        }
        return set.OrderBy(Order).ToArray();
    }

    private static string Describe(Quick q)
    {
        var t = $"{q.Hour:00}:{q.Minute:00}";
        return q.Mode switch
        {
            0 => q.N == 1 ? "每分钟" : $"每 {q.N} 分钟",
            1 => q.Minute == 0 ? "每小时整点" : $"每小时的第 {q.Minute} 分",
            2 => $"每天 {t}",
            3 => $"{DaysText(q.Days!)} {t}",
            _ => $"每年 {q.Month} 月 {q.Day} 日 {t}"
        };
    }

    /// <summary>字段 → 自然语言片段（用于复杂表达式描述组合）。</summary>
    private static string FieldText(string field, string key)
    {
        if (field is "*" or "?")
            return "每" + FieldDef(key).Label;
        var step = System.Text.RegularExpressions.Regex.Match(field, @"^\*/(\d+)$");
        if (step.Success)
            return $"每 {step.Groups[1].Value} {FieldDef(key).Label}";
        if (key == "dow")
        {
            var items = field.Split(',').Select(t =>
            {
                var tokens = t.Split('-');
                if (tokens.Length == 2 && ReadFieldValue(tokens[0], "dow", out var a0) && ReadFieldValue(tokens[1], "dow", out var b0))
                    return $"周{WeekChar(a0)}至周{WeekChar(b0)}";
                return WeekText(ExpandWeekToken(t));
            });
            return string.Join("、", items);
        }
        if (field.Split(',').All(t => ReadFieldValue(t, key, out _)))
            return field.Replace(",", "、") + " " + FieldDef(key).Label;
        return "高级写法";
    }

    private static char WeekChar(int day) => "日一二三四五六"[day % 7];

    private static List<int> ExpandWeekToken(string token)
    {
        var tokens = token.Split('-');
        if (!ReadFieldValue(tokens[0], "dow", out var a))
            return [];
        var b = tokens.Length == 2 && ReadFieldValue(tokens[1], "dow", out var b2) ? b2 : a;
        return Enumerable.Range(a, b - a + 1).Select(i => i % 7).ToList();
    }

    private static string WeekText(List<int> days)
    {
        var ordered = days.Select(d => d % 7).OrderBy(Order).ToList();
        if (ordered.Count == 7)
            return "每天";
        if (ordered.SequenceEqual(new[] { 1, 2, 3, 4, 5 }))
            return "周一至周五";
        if (ordered.SequenceEqual(new[] { 6, 0 }))
            return "每周末";
        if (ordered.Count > 2 && Order(ordered[^1]) - Order(ordered[0]) == ordered.Count - 1)
            return $"周{WeekChar(ordered[0])}至周{WeekChar(ordered[^1])}";
        if (ordered.Count == 1)
            return "周" + WeekChar(ordered[0]);
        return "每" + string.Join("、", ordered.Select(d => "周" + WeekChar(d)));
    }

    /// <summary>时间部分的自然语言描述；组合不出来返回 null（外层用回退句）。</summary>
    private static string? TimeText(string[] fields, string[] keys)
    {
        var raw = new Dictionary<string, string>();
        for (var i = 0; i < fields.Length; i++)
            raw[keys[i]] = fields[i];

        if (raw.ContainsKey("s"))
        {
            var stepSec = System.Text.RegularExpressions.Regex.Match(raw["s"], @"^\*/(\d+)$");
            if (stepSec.Success && raw["m"] == "*" && raw["h"] == "*")
                return $"每 {stepSec.Groups[1].Value} 秒";
            return null;
        }

        var stepMin = System.Text.RegularExpressions.Regex.Match(raw["m"], @"^\*/(\d+)$");
        if (stepMin.Success && raw["h"] == "*")
            return $"每 {stepMin.Groups[1].Value} 分钟";
        if (stepMin.Success)
        {
            // 小时段可以是单值、范围（8-17）或列表（8,12,17），都可能限定触发窗口。
            var hourField = raw["h"];
            var tokens = hourField.Split('-');
            if (tokens.Length == 2 && int.TryParse(tokens[0], out var hA) && int.TryParse(tokens[1], out var hB)
                && hA >= 0 && hA <= 23 && hB >= hA && hB <= 23)
                return $"{hA}-{hB} 时内每 {stepMin.Groups[1].Value} 分钟";
            if (hourField.Split(',').All(t => int.TryParse(t, out var hv) && hv >= 0 && hv <= 23))
                return $"{hourField.Replace(",", "、")} 时内每 {stepMin.Groups[1].Value} 分钟";
            return null;
        }
        if (int.TryParse(raw["m"], out _) && int.TryParse(raw["h"], out _))
            return $"{int.Parse(raw["h"]):00}:{int.Parse(raw["m"]):00}";
        return null;
    }

    /// <summary>复杂表达式（快捷模板之外）的自然语言描述；组合不出来用回退句，不猜。</summary>
    public static string Sentence(string expression)
    {
        var text = expression.Trim();
        if (text.Length > 0 && text[0] == '@')
        {
            var expanded = text.ToLowerInvariant() switch
            {
                "@minutely" => "* * * * *", "@hourly" => "0 * * * *", "@daily" => "0 0 * * *",
                "@weekly" => "0 0 * * 0", "@monthly" => "0 0 1 * *", "@yearly" => "0 0 1 1 *",
                "@weekdays" => "0 0 * * 1-5", "@weekends" => "0 0 * * 0,6",
                _ => text
            };
            if (expanded == text && text != "@secondly")
                return "按自定义计划触发";
            text = expanded == text ? "* * * * * *" : expanded;
        }
        if (TryRead(text, out var q))
            return Describe(q);

        var fields = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var keys = FieldKeysOf(fields.Length);
        if (keys is null)
            return "按自定义计划触发";

        var raw = new Dictionary<string, string>();
        for (var i = 0; i < fields.Length; i++)
            raw[keys[i]] = fields[i];

        var anyDom = raw["dom"] is "*" or "?";
        var anyDow = raw["dow"] is "*" or "?";

        var datePart = "";
        if (raw["mon"] != "*")
            datePart += FieldText(raw["mon"], "mon");
        if (!anyDom)
            datePart += (datePart.Length > 0 ? " " : "") + FieldText(raw["dom"], "dom");
        if (!anyDow)
            datePart += (anyDom ? "" : " 且为") + FieldText(raw["dow"], "dow");

        var timePart = TimeText(fields, keys);
        if (timePart is null)
            return "按自定义计划触发";

        var dateHead = datePart.Length > 0 ? datePart : "每天";
        var sentence = $"{dateHead} {timePart} 触发".Replace("每天 每", "每");
        if (sentence.EndsWith("分钟 触发") || sentence.EndsWith("秒 触发"))
            sentence = sentence.Replace(" 触发", "触发一次");
        else
            sentence = sentence.Replace(" 触发", "触发");
        return sentence;
    }

    private static string DaysText(int[] d)
    {
        static string N(int x) => "周" + "日一二三四五六"[x];
        if (d.Length == 7)
            return "每天";
        if (d.SequenceEqual(new[] { 6, 0 }))
            return "每周末";
        if (d.Length >= 3 && Order(d[^1]) - Order(d[0]) == d.Length - 1)
            return $"{N(d[0])}至{N(d[^1])}";
        return "每" + string.Join("、", d.Select(N));
    }
}
