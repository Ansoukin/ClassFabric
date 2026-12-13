
namespace ClassIsland.Core.Abstractions.Controls;

/// <summary>
/// 第四代触发器编辑器基类。相比 <see cref="TriggerSettingsControlBase{T}"/>：
/// 1. 实现 <see cref="ICardEditor"/>，由宿主画卡片头部；
/// 2. 提供 <see cref="OnSettingsAttached"/>，此时 <c>Settings</c> 一定可用（构造函数里它还是 null）。
/// 现有的插件与控件继续继承旧基类即可，行为不变。
/// </summary>
/// <typeparam name="T">触发器设置类型。必须直接作为本类的泛型参数（宿主据此反序列化设置）。</typeparam>
public abstract class TriggerEditorBase<T> : TriggerSettingsControlBase<T>, ICardEditor where T : class
{
    private object? _attachedSettings;

    /// <inheritdoc />
    public CardState Card { get; } = new();

    /// <summary>
    /// 设置对象第一次可用时调用，且每个设置对象只调用一次。在这里读 <c>Settings</c>、初始化视图模型、
    /// 设置 <see cref="Card"/> 的图标与摘要。
    /// </summary>
    protected virtual void OnSettingsAttached() { }

    /// <summary>
    /// 确保初始化已执行，幂等。收起态的面板不参与渲染，编辑器可能长时间不进可视树，
    /// 摘要就一直是空的；宿主在取得设置控件后立即调用它，让摘要不必等展开才出现。
    /// </summary>
    public void EnsureAttached()
    {
        if (ReferenceEquals(_attachedSettings, SettingsInternal)) return;
        _attachedSettings = SettingsInternal;
        try
        {
            OnSettingsAttached();
        }
        catch (Exception ex)
        {
            OnSettingsAttachFailed(ex);
        }
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        EnsureAttached();
    }

    /// <summary>
    /// <see cref="OnSettingsAttached"/> 抛出异常时调用。默认行为：记录到跟踪输出，并把失败原因写到
    /// <see cref="CardState.Fault"/>，宿主会显示失败说明并隐藏面板，不影响其它条目。需要自定义处理时重写。
    /// </summary>
    protected virtual void OnSettingsAttachFailed(Exception ex)
    {
        System.Diagnostics.Trace.TraceError($"{GetType().FullName}.OnSettingsAttached 失败：{ex}");
        Card.Fault = ex.Message;
    }
}

/// <summary>
/// 第四代行动编辑器基类。含义同 <see cref="TriggerEditorBase{T}"/>，基于 <see cref="ActionSettingsControlBase{TSettings}"/>。
/// </summary>
/// <typeparam name="T">行动设置类型。必须直接作为本类的泛型参数。</typeparam>
public abstract class ActionEditorBase<T> : ActionSettingsControlBase<T>, ICardEditor where T : class
{
    private object? _attachedSettings;

    /// <inheritdoc />
    public CardState Card { get; } = new();

    /// <inheritdoc cref="TriggerEditorBase{T}.OnSettingsAttached"/>
    protected virtual void OnSettingsAttached() { }

    /// <inheritdoc cref="TriggerEditorBase{T}.EnsureAttached"/>
    public void EnsureAttached()
    {
        if (ReferenceEquals(_attachedSettings, SettingsInternal)) return;
        _attachedSettings = SettingsInternal;
        try
        {
            OnSettingsAttached();
        }
        catch (Exception ex)
        {
            OnSettingsAttachFailed(ex);
        }
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        EnsureAttached();
    }

    /// <summary>
    /// <see cref="OnSettingsAttached"/> 抛出异常时调用。默认行为：记录到跟踪输出，并把失败原因写到
    /// <see cref="CardState.Fault"/>，宿主会显示失败说明并隐藏面板，不影响其它条目。需要自定义处理时重写。
    /// </summary>
    protected virtual void OnSettingsAttachFailed(Exception ex)
    {
        System.Diagnostics.Trace.TraceError($"{GetType().FullName}.OnSettingsAttached 失败：{ex}");
        Card.Fault = ex.Message;
    }
}
