using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Assets.Localization.Controls;
using ClassIsland.Core.Icons;

namespace ClassIsland.Core.Controls.Automation;

/// <summary>
/// 第四代自动化的“步骤行”宿主：触发器与行动共用。一行 = 前导区（拖动/删除）+ 类型区（类型下拉/按钮）
/// + 摘要头（仅卡片编辑器）+ 状态区（错误/管理员/进度）+ 主体（编辑器）。
/// </summary>
/// <remarks>
/// 编辑器实现 <see cref="ICardEditor"/> 时：头部显示 <see cref="ICardEditor.Card"/> 的图标与摘要，主体套卡片框并可折叠，
/// 面板左缘与行边框对齐（不缩进）。否则主体始终显示、不套框，和第三代外观一致。
/// 宿主不查找可视树、不在代码里造按钮——编辑器只管写 <see cref="CardState"/>。
/// </remarks>
public class AutomationStepRow : TemplatedControl
{
    /// <summary>前导区（拖动手柄、删除按钮）。</summary>
    public static readonly StyledProperty<object?> LeadingProperty = AvaloniaProperty.Register<AutomationStepRow, object?>(nameof(Leading));
    /// <summary>类型区（类型下拉或“更换类型”按钮）。</summary>
    public static readonly StyledProperty<object?> HeaderProperty = AvaloniaProperty.Register<AutomationStepRow, object?>(nameof(Header));
    /// <summary>状态区（错误、管理员、运行进度）。</summary>
    public static readonly StyledProperty<object?> StatusProperty = AvaloniaProperty.Register<AutomationStepRow, object?>(nameof(Status));
    /// <summary>设置控件。</summary>
    public static readonly StyledProperty<Control?> EditorProperty = AvaloniaProperty.Register<AutomationStepRow, Control?>(nameof(Editor));
    /// <summary>主体外边距（仅普通控件时的留白）。</summary>
    public static readonly StyledProperty<Thickness> BodyPaddingProperty = AvaloniaProperty.Register<AutomationStepRow, Thickness>(nameof(BodyPadding));

    /// <summary>摘要（来自编辑器的 <see cref="CardState"/>）。</summary>
    public static readonly StyledProperty<string?> SummaryProperty = AvaloniaProperty.Register<AutomationStepRow, string?>(nameof(Summary));
    /// <summary>摘要图标字形。</summary>
    public static readonly StyledProperty<string?> GlyphProperty = AvaloniaProperty.Register<AutomationStepRow, string?>(nameof(Glyph));
    /// <summary>是否展开。双向同步到编辑器的 <see cref="CardState.IsExpanded"/>。</summary>
    public static readonly StyledProperty<bool> IsExpandedProperty = AvaloniaProperty.Register<AutomationStepRow, bool>(nameof(IsExpanded), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);
    /// <summary>编辑器内容是否无效。</summary>
    public static readonly StyledProperty<bool> IsInvalidProperty = AvaloniaProperty.Register<AutomationStepRow, bool>(nameof(IsInvalid));
    /// <summary>当前编辑器是否是卡片编辑器。</summary>
    public static readonly StyledProperty<bool> HasCardProperty = AvaloniaProperty.Register<AutomationStepRow, bool>(nameof(HasCard));
    /// <summary>主体当前是否可见（无编辑器时隐藏；卡片编辑器收起时隐藏）。</summary>
    public static readonly StyledProperty<bool> IsBodyVisibleProperty = AvaloniaProperty.Register<AutomationStepRow, bool>(nameof(IsBodyVisible));
    /// <summary>展开箭头字形，随展开状态变化。</summary>
    public static readonly StyledProperty<string> ChevronGlyphProperty = AvaloniaProperty.Register<AutomationStepRow, string>(nameof(ChevronGlyph), ChevronDown);

    private static readonly string ChevronDown = char.ConvertFromUtf32((int)FluentIconKind.ChevronDownRegular);
    private static readonly string ChevronUp = char.ConvertFromUtf32((int)FluentIconKind.ChevronUpRegular);

    /// <summary>自定义头部内容（来自 <see cref="CardState.HeaderContent"/>）。</summary>
    public static readonly StyledProperty<object?> HeaderContentProperty = AvaloniaProperty.Register<AutomationStepRow, object?>(nameof(HeaderContent));
    /// <summary>是否有自定义头部内容。</summary>
    public static readonly StyledProperty<bool> HasHeaderContentProperty = AvaloniaProperty.Register<AutomationStepRow, bool>(nameof(HasHeaderContent));
    /// <summary>是否显示摘要文字（没有自定义头部内容时为 true）。</summary>
    public static readonly StyledProperty<bool> ShowSummaryTextProperty = AvaloniaProperty.Register<AutomationStepRow, bool>(nameof(ShowSummaryText), true);
    /// <summary>编辑器加载失败的原因（来自 <see cref="CardState.Fault"/>）。</summary>
    public static readonly StyledProperty<string?> FaultProperty = AvaloniaProperty.Register<AutomationStepRow, string?>(nameof(Fault));

    private CardState? _card;
    private Button? _summaryButton;

    /// <inheritdoc cref="LeadingProperty"/>
    public object? Leading { get => GetValue(LeadingProperty); set => SetValue(LeadingProperty, value); }
    /// <inheritdoc cref="HeaderProperty"/>
    public object? Header { get => GetValue(HeaderProperty); set => SetValue(HeaderProperty, value); }
    /// <inheritdoc cref="StatusProperty"/>
    public object? Status { get => GetValue(StatusProperty); set => SetValue(StatusProperty, value); }
    /// <inheritdoc cref="EditorProperty"/>
    public Control? Editor { get => GetValue(EditorProperty); set => SetValue(EditorProperty, value); }
    /// <inheritdoc cref="BodyPaddingProperty"/>
    public Thickness BodyPadding { get => GetValue(BodyPaddingProperty); set => SetValue(BodyPaddingProperty, value); }
    /// <inheritdoc cref="SummaryProperty"/>
    public string? Summary { get => GetValue(SummaryProperty); private set => SetValue(SummaryProperty, value); }
    /// <inheritdoc cref="GlyphProperty"/>
    public string? Glyph { get => GetValue(GlyphProperty); private set => SetValue(GlyphProperty, value); }
    /// <inheritdoc cref="IsExpandedProperty"/>
    public bool IsExpanded { get => GetValue(IsExpandedProperty); set => SetValue(IsExpandedProperty, value); }
    /// <inheritdoc cref="IsInvalidProperty"/>
    public bool IsInvalid { get => GetValue(IsInvalidProperty); private set => SetValue(IsInvalidProperty, value); }
    /// <inheritdoc cref="HasCardProperty"/>
    public bool HasCard { get => GetValue(HasCardProperty); private set => SetValue(HasCardProperty, value); }
    /// <inheritdoc cref="IsBodyVisibleProperty"/>
    public bool IsBodyVisible { get => GetValue(IsBodyVisibleProperty); private set => SetValue(IsBodyVisibleProperty, value); }
    /// <inheritdoc cref="HeaderContentProperty"/>
    public object? HeaderContent { get => GetValue(HeaderContentProperty); private set => SetValue(HeaderContentProperty, value); }
    /// <inheritdoc cref="HasHeaderContentProperty"/>
    public bool HasHeaderContent { get => GetValue(HasHeaderContentProperty); private set => SetValue(HasHeaderContentProperty, value); }
    /// <inheritdoc cref="ShowSummaryTextProperty"/>
    public bool ShowSummaryText { get => GetValue(ShowSummaryTextProperty); private set => SetValue(ShowSummaryTextProperty, value); }
    /// <inheritdoc cref="FaultProperty"/>
    public string? Fault { get => GetValue(FaultProperty); private set => SetValue(FaultProperty, value); }
    /// <inheritdoc cref="ChevronGlyphProperty"/>
    public string ChevronGlyph { get => GetValue(ChevronGlyphProperty); private set => SetValue(ChevronGlyphProperty, value); }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(AutomationStepRow);

    /// <summary>
    /// 设置控件创建失败时的占位：显示一条错误提示而不是让整个自动化页崩溃。宿主在取得设置控件时应 try/catch 并使用它。
    /// </summary>
    public static Control CreateFault(string? kindId, Exception ex) => new NoticeBox
    {
        Level = NoteLevel.Error,
        Text = string.Format(Localization.AutoStepLoadFailedFmt, kindId, ex.Message)
    };

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == EditorProperty)
        {
            BindCard((change.NewValue as ICardEditor)?.Card);
        }
        else if (change.Property == IsExpandedProperty)
        {
            if (_card != null) _card.IsExpanded = IsExpanded;
            ChevronGlyph = IsExpanded ? ChevronUp : ChevronDown;
            PseudoClasses.Set(":expanded", IsExpanded);
            UpdateBodyVisible();
        }
        else if (change.Property == IsInvalidProperty)
        {
            PseudoClasses.Set(":invalid", IsInvalid);
        }
        else if (change.Property == FaultProperty)
        {
            UpdateBodyVisible();
        }
        else if (change.Property == HasCardProperty)
        {
            PseudoClasses.Set(":card", HasCard);
            UpdateBodyVisible();
        }
    }

    private void BindCard(CardState? card)
    {
        if (_card != null) _card.PropertyChanged -= OnCardChanged;
        _card = card;
        HasCard = card != null;
        if (card != null)
        {
            card.PropertyChanged += OnCardChanged;
            // 编辑器的初始化不必等它进可视树：收起态的面板不渲染，
            // 等展开才初始化会让摘要一直空着。这里立即拉起。
            (Editor as ICardEditor)?.EnsureAttached();
            SyncFromCard();
        }
        else
        {
            Summary = null;
            Glyph = null;
            IsInvalid = false;
            Fault = null;
            HeaderContent = null;
            HasHeaderContent = false;
            ShowSummaryText = true;
            PseudoClasses.Set(":frameless", false);
            PseudoClasses.Set(":fault", false);
            SetCurrentValue(IsExpandedProperty, false);
        }
        UpdateBodyVisible();
    }

    private void OnCardChanged(object? sender, PropertyChangedEventArgs e) => SyncFromCard();

    private void SyncFromCard()
    {
        if (_card == null) return;
        Fault = _card.Fault;
        var faulted = !string.IsNullOrEmpty(_card.Fault);
        Summary = faulted ? string.Format(Localization.AutoStepFaultSummaryFmt, _card.Fault) : _card.Summary;
        Glyph = _card.Glyph;
        IsInvalid = faulted || _card.IsInvalid;
        HeaderContent = faulted ? null : _card.HeaderContent;
        HasHeaderContent = HeaderContent != null;
        ShowSummaryText = !HasHeaderContent;
        PseudoClasses.Set(":frameless", _card.Frameless);
        PseudoClasses.Set(":fault", faulted);
        if (IsExpanded != _card.IsExpanded) SetCurrentValue(IsExpandedProperty, _card.IsExpanded);
    }

    private void UpdateBodyVisible() => IsBodyVisible = Editor != null && string.IsNullOrEmpty(Fault) && (!HasCard || IsExpanded);

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_summaryButton != null) _summaryButton.Click -= OnSummaryClick;
        _summaryButton = e.NameScope.Find<Button>("PART_Summary");
        if (_summaryButton != null) _summaryButton.Click += OnSummaryClick;
    }

    private void OnSummaryClick(object? sender, RoutedEventArgs e) => SetCurrentValue(IsExpandedProperty, !IsExpanded);

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_card != null)
        {
            _card.PropertyChanged -= OnCardChanged; // 防重复订阅
            _card.PropertyChanged += OnCardChanged;
            SyncFromCard();
        }
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_card != null) _card.PropertyChanged -= OnCardChanged;
        base.OnDetachedFromVisualTree(e);
    }
}
