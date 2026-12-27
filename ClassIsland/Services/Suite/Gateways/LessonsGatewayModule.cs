using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Shared.Enums;
using ClassIsland.Shared.Models.Profile;
using ClassIsland.Suite.Protocol;
using ClassIsland.Suite.Protocol.Models;
using ClassIsland.Suite.Protocol.Rpc;

namespace ClassIsland.Services.Suite.Gateways;

/// <summary>
/// 课表与当前进度只读能力域（<c>host.lessons.*</c>）。
/// </summary>
public sealed class LessonsGatewayModule : ISuiteGatewayModule
{
    private readonly ILessonsService _lessonsService;
    private readonly IProfileService _profileService;
    private readonly IExactTimeService _exactTimeService;

    public LessonsGatewayModule(
        ILessonsService lessonsService,
        IProfileService profileService,
        IExactTimeService exactTimeService)
    {
        _lessonsService = lessonsService;
        _profileService = profileService;
        _exactTimeService = exactTimeService;
    }

    public IEnumerable<SuiteGatewayRoute> GetRoutes()
    {
        yield return new SuiteGatewayRoute(
            SuiteMethods.HostLessonsGetCurrent,
            SuiteGatewayTier.ReadOnly,
            HandleGetCurrentAsync);

        yield return new SuiteGatewayRoute(
            SuiteMethods.HostLessonsGetTodaySchedule,
            SuiteGatewayTier.ReadOnly,
            HandleGetTodayScheduleAsync);

        yield return new SuiteGatewayRoute(
            SuiteMethods.HostLessonsGetScheduleByDate,
            SuiteGatewayTier.ReadOnly,
            HandleGetScheduleByDateAsync);
    }

    public SuiteLessonsSnapshot BuildCurrentLessonsSnapshot()
    {
        var state = _lessonsService.CurrentState;
        var currentSubject = _lessonsService.CurrentSubject?.Name;
        var nextSubject = _lessonsService.NextClassSubject is { } next && !string.IsNullOrWhiteSpace(next.Name)
            ? next.Name
            : null;

        DateTimeOffset? endUtc = null;
        var nowLocal = _exactTimeService.GetCurrentLocalDateTime();
        var left = state switch
        {
            TimeState.OnClass => _lessonsService.OnClassLeftTime,
            TimeState.Breaking => _lessonsService.OnBreakingTimeLeftTime,
            _ => TimeSpan.Zero
        };
        if (left > TimeSpan.Zero)
        {
            endUtc = new DateTimeOffset(nowLocal + left, TimeZoneInfo.Local.GetUtcOffset(nowLocal)).ToUniversalTime();
        }

        return new SuiteLessonsSnapshot(
            CurrentState: (int)state,
            CurrentSubjectName: string.IsNullOrWhiteSpace(currentSubject) ? null : currentSubject,
            NextSubjectName: nextSubject,
            CurrentStateEndUtc: endUtc);
    }

    private ValueTask<JsonElement?> HandleGetCurrentAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var snapshot = BuildCurrentLessonsSnapshot();
        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(snapshot));
    }

    private ValueTask<JsonElement?> HandleGetTodayScheduleAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var today = _exactTimeService.GetCurrentLocalDateTime();
        var plan = _lessonsService.CurrentClassPlan ?? _lessonsService.GetClassPlanByDate(today);
        var snapshot = BuildScheduleSnapshot(today, plan, isToday: true);
        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(snapshot));
    }

    private ValueTask<JsonElement?> HandleGetScheduleByDateAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var req = SuiteJsonSerializer.Deserialize<SuiteScheduleByDateRequest>(parameters)
            ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "缺少 dateIso 参数（格式 yyyy-MM-dd）。");

        if (!DateOnly.TryParseExact(req.DateIso?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateOnly))
        {
            throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, $"日期格式无效：'{req.DateIso}'，需为 yyyy-MM-dd。");
        }

        var today = _exactTimeService.GetCurrentLocalDateTime();
        var isToday = DateOnly.FromDateTime(today) == dateOnly;
        var targetDateTime = dateOnly.ToDateTime(TimeOnly.MinValue);
        var plan = isToday
            ? (_lessonsService.CurrentClassPlan ?? _lessonsService.GetClassPlanByDate(targetDateTime))
            : _lessonsService.GetClassPlanByDate(targetDateTime);

        var snapshot = BuildScheduleSnapshot(targetDateTime, plan, isToday);
        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(snapshot));
    }

    private SuiteTodayScheduleSnapshot BuildScheduleSnapshot(DateTime targetDate, ClassPlan? plan, bool isToday)
    {
        var entries = new List<SuiteScheduleEntry>();

        if (plan is not null)
        {
            var subjects = _profileService.Profile.Subjects;
            var currentItem = isToday ? _lessonsService.CurrentTimeLayoutItem : null;
            var classMap = plan.Classes
                .Where(c => c.CurrentTimeLayoutItem is not null)
                .GroupBy(c => c.CurrentTimeLayoutItem)
                .ToDictionary(g => g.Key, g => g.First());

            foreach (var item in plan.ValidTimeLayoutItems)
            {
                if (item.TimeType is not (0 or 1))
                {
                    continue;
                }

                var isCurrent = isToday && currentItem is not null &&
                                (ReferenceEquals(item, currentItem) ||
                                 (item.StartTime == currentItem.StartTime && item.EndTime == currentItem.EndTime && item.TimeType == currentItem.TimeType));

                if (item.TimeType == 0 && classMap.TryGetValue(item, out var classInfo))
                {
                    subjects.TryGetValue(classInfo.SubjectId, out var subject);
                    var name = !string.IsNullOrWhiteSpace(subject?.Name) ? subject.Name : Subject.Fallback.Name;
                    var initial = !string.IsNullOrWhiteSpace(subject?.Initial) ? subject.Initial : Subject.Fallback.Initial;
                    var location = !string.IsNullOrWhiteSpace(classInfo.Location)
                        ? classInfo.Location
                        : subject?.Location;

                    entries.Add(new SuiteScheduleEntry(
                        SubjectId: classInfo.SubjectId.ToString(),
                        SubjectName: name,
                        SubjectInitial: initial,
                        TeacherName: string.IsNullOrWhiteSpace(subject?.TeacherName) ? null : subject.TeacherName,
                        Location: string.IsNullOrWhiteSpace(location) ? null : location,
                        StartTime: item.StartTime.ToString(@"hh\:mm\:ss"),
                        EndTime: item.EndTime.ToString(@"hh\:mm\:ss"),
                        TimeType: item.TimeType,
                        IsCurrent: isCurrent));
                }
                else
                {
                    var breakName = string.IsNullOrWhiteSpace(item.BreakName) ? "课间休息" : item.BreakName;
                    entries.Add(new SuiteScheduleEntry(
                        SubjectId: string.Empty,
                        SubjectName: breakName,
                        SubjectInitial: breakName[..1],
                        TeacherName: null,
                        Location: null,
                        StartTime: item.StartTime.ToString(@"hh\:mm\:ss"),
                        EndTime: item.EndTime.ToString(@"hh\:mm\:ss"),
                        TimeType: item.TimeType,
                        IsCurrent: isCurrent));
                }
            }
        }

        return new SuiteTodayScheduleSnapshot(
            DateIso: targetDate.ToString("yyyy-MM-dd"),
            ClassPlanName: plan?.Name,
            IsClassPlanEnabled: _lessonsService.IsClassPlanEnabled,
            Entries: entries);
    }
}
