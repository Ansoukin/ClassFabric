using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Suite.Protocol;
using ClassIsland.Suite.Protocol.Models;
using ClassIsland.Suite.Protocol.Rpc;

namespace ClassIsland.Services.Suite.Gateways;

/// <summary>
/// 档案只读能力域（<c>host.profile.get*</c>）及写接口权限围栏占位（<c>host.profile.mutate</c>）。
/// </summary>
public sealed class ProfileGatewayModule : ISuiteGatewayModule
{
    private readonly IProfileService _profileService;

    public ProfileGatewayModule(IProfileService profileService)
    {
        _profileService = profileService;
    }

    public IEnumerable<SuiteGatewayRoute> GetRoutes()
    {
        yield return new SuiteGatewayRoute(
            SuiteMethods.HostProfileGetSubjects,
            SuiteGatewayTier.ReadOnly,
            HandleGetSubjectsAsync);

        yield return new SuiteGatewayRoute(
            SuiteMethods.HostProfileGetSummary,
            SuiteGatewayTier.ReadOnly,
            HandleGetSummaryAsync);

        // Tier 2 写接口占位：普通伴生通道会被路由中间件直接以 -32002 拦截。
        yield return new SuiteGatewayRoute(
            SuiteMethods.HostProfileMutate,
            SuiteGatewayTier.AuthorizedWriter,
            HandleMutateReservedAsync);
    }

    private ValueTask<JsonElement?> HandleGetSubjectsAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var subjects = new List<SuiteSubjectInfo>();
        foreach (var (id, subject) in _profileService.Profile.Subjects)
        {
            subjects.Add(new SuiteSubjectInfo(
                Id: id.ToString(),
                Name: subject.Name,
                Initial: subject.Initial,
                TeacherName: string.IsNullOrWhiteSpace(subject.TeacherName) ? null : subject.TeacherName,
                Location: string.IsNullOrWhiteSpace(subject.Location) ? null : subject.Location,
                IsOutdoor: subject.IsOutDoor,
                ColorHex: string.IsNullOrWhiteSpace(subject.ColorHex) ? null : subject.ColorHex));
        }

        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(subjects));
    }

    private ValueTask<JsonElement?> HandleGetSummaryAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var profile = _profileService.Profile;
        var summary = new SuiteProfileSummarySnapshot(
            ProfilePath: _profileService.CurrentProfilePath,
            ProfileName: profile.Name,
            SubjectCount: profile.Subjects.Count,
            ClassPlanCount: profile.ClassPlans.Count,
            TimeLayoutCount: profile.TimeLayouts.Count,
            IsTrusted: _profileService.IsCurrentProfileTrusted);
        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(summary));
    }

    private static ValueTask<JsonElement?> HandleMutateReservedAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        throw new SuiteRpcException(
            SuiteErrorCodes.GatewayUnavailable,
            "课表事务写入通道将在后续 MCP 阶段正式开放。");
    }
}
