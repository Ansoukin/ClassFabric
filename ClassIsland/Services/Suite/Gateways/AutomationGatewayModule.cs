using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Services.Automation.Triggers;
using ClassIsland.Suite.Protocol;
using ClassIsland.Suite.Protocol.Models;
using ClassIsland.Suite.Protocol.Rpc;
using Microsoft.Extensions.DependencyInjection;

namespace ClassIsland.Services.Suite.Gateways;

/// <summary>
/// 第四代自动化跨进程桥接域（事件上报、状态缓存、工作流只读清单、信号广播及 Tier 2 写入占位）。
/// </summary>
public sealed class AutomationGatewayModule : ISuiteGatewayModule
{
    private readonly IServiceProvider _serviceProvider;
    private readonly SignalTriggerHandlerService _signalTriggerHandlerService;
    private readonly Action<string, string, string?> _emitEventCallback;
    private readonly Action<string, string, IReadOnlyDictionary<string, string?>> _reportStateCallback;

    public AutomationGatewayModule(
        IServiceProvider serviceProvider,
        SignalTriggerHandlerService signalTriggerHandlerService,
        Action<string, string, string?> emitEventCallback,
        Action<string, string, IReadOnlyDictionary<string, string?>> reportStateCallback)
    {
        _serviceProvider = serviceProvider;
        _signalTriggerHandlerService = signalTriggerHandlerService;
        _emitEventCallback = emitEventCallback;
        _reportStateCallback = reportStateCallback;
    }

    public IEnumerable<SuiteGatewayRoute> GetRoutes()
    {
        yield return new SuiteGatewayRoute(
            SuiteMethods.HostAutomationListWorkflows,
            SuiteGatewayTier.ReadOnly,
            HandleListWorkflowsAsync);

        yield return new SuiteGatewayRoute(
            SuiteMethods.HostAutomationEmitSignal,
            SuiteGatewayTier.ControlledUi,
            HandleEmitSignalAsync,
            RateLimitPerMinute: 60);

        yield return new SuiteGatewayRoute(
            SuiteMethods.AutomationEmitEvent,
            SuiteGatewayTier.ControlledUi,
            HandleEmitEventAsync,
            RateLimitPerMinute: 120);

        yield return new SuiteGatewayRoute(
            SuiteMethods.AutomationReportState,
            SuiteGatewayTier.ControlledUi,
            HandleReportStateAsync);

        // Tier 2 写接口占位：普通伴生通道直接返回 -32002。
        yield return new SuiteGatewayRoute(
            SuiteMethods.HostAutomationRunWorkflow,
            SuiteGatewayTier.AuthorizedWriter,
            HandleRunWorkflowReservedAsync);
    }

    private ValueTask<JsonElement?> HandleListWorkflowsAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var automationService = _serviceProvider.GetService<IAutomationService>();
        var list = new List<SuiteWorkflowSummary>();
        if (automationService is not null)
        {
            foreach (var wf in automationService.Workflows)
            {
                list.Add(new SuiteWorkflowSummary(
                    Id: wf.ActionSet.Guid.ToString(),
                    Name: wf.ActionSet.Name ?? string.Empty,
                    IsEnabled: wf.ActionSet.IsEnabled,
                    IsConditionEnabled: wf.IsConditionEnabled,
                    TriggerCount: wf.Triggers.Count,
                    ActionCount: wf.ActionSet.ActionItems.Count));
            }
        }

        return ValueTask.FromResult(SuiteJsonSerializer.SerializeToElement(list));
    }

    private ValueTask<JsonElement?> HandleEmitSignalAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var req = SuiteJsonSerializer.Deserialize<SuiteEmitSignalRequest>(parameters)
            ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "缺少 host.automation.emitSignal 请求参数。");

        if (string.IsNullOrWhiteSpace(req.SignalName))
        {
            throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "信号名称不能为空。");
        }

        _signalTriggerHandlerService.EmitSignal(req.SignalName.Trim(), req.IsRevert);
        return ValueTask.FromResult<JsonElement?>(null);
    }

    private ValueTask<JsonElement?> HandleEmitEventAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var req = SuiteJsonSerializer.Deserialize<SuiteAutomationEmitEventRequest>(parameters)
            ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "缺少 automation.emitEvent 请求参数。");

        if (string.IsNullOrWhiteSpace(req.EventId))
        {
            throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "事件标识不能为空。");
        }

        _emitEventCallback(context.PeerAppId, req.EventId.Trim(), req.PayloadJson);
        return ValueTask.FromResult<JsonElement?>(null);
    }

    private ValueTask<JsonElement?> HandleReportStateAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        var req = SuiteJsonSerializer.Deserialize<SuiteAutomationReportStateRequest>(parameters)
            ?? throw new SuiteRpcException(SuiteErrorCodes.InvalidParams, "缺少 automation.reportState 请求参数。");

        if (req.States is { Count: > 0 })
        {
            _reportStateCallback(context.Connection.ConnectionId, context.PeerAppId, req.States);
        }

        return ValueTask.FromResult<JsonElement?>(null);
    }

    private static ValueTask<JsonElement?> HandleRunWorkflowReservedAsync(SuiteGatewayContext context, JsonElement? parameters)
    {
        throw new SuiteRpcException(
            SuiteErrorCodes.GatewayUnavailable,
            "自动化工作流远程执行将在后续 MCP 阶段正式开放。");
    }
}
