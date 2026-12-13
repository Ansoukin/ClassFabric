using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ClassIsland.Core.Abstractions.Controls;

/// <summary>
/// 第四代自动化“卡片编辑器”契约。设置控件实现它，宿主（<c>AutomationStepRow</c>）就会在行内
/// 画出“图标 + 摘要 + 展开箭头”的头部，并把控件本体当作可折叠的卡片面板。
/// 不实现它的设置控件照旧作为普通行内控件显示，不受影响。
/// </summary>
/// <remarks>
/// 推荐直接继承 <see cref="TriggerEditorBase{T}"/> / <see cref="ActionEditorBase{T}"/>，它们已经实现了本接口。
/// </remarks>
public interface ICardEditor
{
    /// <summary>卡片的头部状态。宿主只读它，并在用户点击头部时写回 <see cref="CardState.IsExpanded"/>。</summary>
    CardState Card { get; }

    /// <summary>
    /// 确保编辑器完成初始化（幂等）。收起态的面板不参与渲染，编辑器可能长时间不进可视树；
    /// 宿主在取得设置控件后立即调用它，摘要不必等展开才出现。默认实现为空，
    /// <see cref="TriggerEditorBase{T}"/> 与 <see cref="ActionEditorBase{T}"/> 已正确实现。
    /// </summary>
    void EnsureAttached() { }
}

/// <summary>
/// 卡片头部状态：编辑器写 <see cref="Summary"/> / <see cref="Glyph"/> / <see cref="IsInvalid"/>，
/// 宿主与编辑器共同读写 <see cref="IsExpanded"/>。属性变化时触发 <see cref="PropertyChanged"/>，值相同不触发。
/// </summary>
public sealed class CardState : INotifyPropertyChanged
{
    private string? _summary;
    private string? _glyph;
    private bool _isInvalid;
    private bool _isExpanded;
    private object? _headerContent;
    private bool _frameless;
    private string? _fault;

    /// <summary>收起时头部显示的一句话摘要，如“每天 08:00”“30 分钟后关机”。应是“意图”而不是语法。</summary>
    public string? Summary { get => _summary; set => Set(ref _summary, value); }

    /// <summary>头部左侧图标（Fluent 图标字形字符串，可用 <c>FluentIconKind</c> 转换）。为空则不显示图标。</summary>
    public string? Glyph { get => _glyph; set => Set(ref _glyph, value); }

    /// <summary>当前内容是否无效。无效时头部摘要变红；无效值绝不能写入设置对象。</summary>
    public bool IsInvalid { get => _isInvalid; set => Set(ref _isInvalid, value); }

    /// <summary>面板是否展开。默认收起；编辑器可在 <c>OnSettingsAttached</c> 里按需设为展开。</summary>
    public bool IsExpanded { get => _isExpanded; set => Set(ref _isExpanded, value); }

    /// <summary>
    /// 【进阶】自定义头部内容，显示在图标与箭头之间，替代 <see cref="Summary"/> 的文字。
    /// 例如摘要里要放多个小标签。仍应同时写 <see cref="Summary"/>，读屏和折叠态回退都用它。
    /// </summary>
    public object? HeaderContent { get => _headerContent; set => Set(ref _headerContent, value); }

    /// <summary>
    /// 【进阶】为 true 时宿主不画面板外框（底色、描边、内距），由编辑器自己的容器负责。
    /// 头部、折叠、失败兜底仍由宿主负责。默认 false。
    /// </summary>
    public bool Frameless { get => _frameless; set => Set(ref _frameless, value); }

    /// <summary>
    /// 编辑器加载失败的原因。由基类在 <c>OnSettingsAttached</c> 抛出异常时设置；设置后宿主在头部显示红色失败说明，
    /// 并隐藏面板，其余条目不受影响。一般不需要手动设置。
    /// </summary>
    public string? Fault { get => _fault; set => Set(ref _fault, value); }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
