using Avalonia;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Models.Automation;

namespace ClassIsland.Core.Controls.Automation;

/// <summary>
/// 触发器行：在 <see cref="AutomationStepRow"/> 上加“按触发器设置取得设置控件”。
/// 取代第三代的 <c>TriggerSettingsControlPresenter</c>。
/// </summary>
public class TriggerStepRow : AutomationStepRow
{
    /// <summary>触发器设置项。</summary>
    public static readonly StyledProperty<TriggerSettings?> TriggerProperty = AvaloniaProperty.Register<TriggerStepRow, TriggerSettings?>(nameof(Trigger));
    /// <summary>触发器 ID。更换类型时变化，用于重建设置控件。</summary>
    public static readonly StyledProperty<string?> TriggerIdProperty = AvaloniaProperty.Register<TriggerStepRow, string?>(nameof(TriggerId));

    /// <inheritdoc cref="TriggerProperty"/>
    public TriggerSettings? Trigger { get => GetValue(TriggerProperty); set => SetValue(TriggerProperty, value); }
    /// <inheritdoc cref="TriggerIdProperty"/>
    public string? TriggerId { get => GetValue(TriggerIdProperty); set => SetValue(TriggerIdProperty, value); }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(AutomationStepRow);

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TriggerProperty || change.Property == TriggerIdProperty)
        {
            Resolve();
        }
    }

    private void Resolve()
    {
        if (Trigger is not { AssociatedTriggerInfo: { } info })
        {
            Editor = null;
            return;
        }

        try
        {
            var settings = Trigger.Settings;
            var control = TriggerSettingsControlBase.GetInstance(info, ref settings);
            Trigger.Settings = settings;
            Editor = control;
        }
        catch (Exception ex)
        {
            Editor = CreateFault(Trigger.Id, ex);
        }
    }
}

