using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Models.Rules;
using ClassIsland.Services.Suite;
using ClassIsland.Shared;

namespace ClassIsland.Controls.RuleSettingsControls;

public partial class SuiteStateRuleSettingsControl : RuleSettingsControlBase<SuiteStateRuleSettings>
{
    private readonly ISuiteBusHostService? _hostService = IAppHost.TryGetService<ISuiteBusHostService>();
    private bool _loading;

    public SuiteStateRuleSettingsControl()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        AppComboBox.SelectionChanged += (_, _) => OnAppChanged();
        StatePresetComboBox.SelectionChanged += (_, _) => OnStatePresetChanged();
        MatchModeComboBox.SelectionChanged += (_, _) => OnMatchModeChanged();
        ValuePresetComboBox.SelectionChanged += (_, _) => OnValuePresetChanged();
        StateKeyBox.TextChanged += (_, _) => OnCustomStateKeyEdited();
        ExpectedValueBox.TextChanged += (_, _) => OnCustomValueEdited();
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        _loading = true;
        try
        {
            AppComboBox.Items.Clear();
            var apps = SuiteAutomationCatalog.BuildAppOptions(_hostService, includeAnyOption: false, Settings.AppId);
            var appIndex = 0;
            for (var i = 0; i < apps.Count; i++)
            {
                AppComboBox.Items.Add(new ComboBoxItem { Content = apps[i].DisplayLabel, Tag = apps[i].AppId });
                if (string.Equals(apps[i].AppId, Settings.AppId, StringComparison.OrdinalIgnoreCase))
                {
                    appIndex = i;
                }
            }
            if (AppComboBox.Items.Count > 0)
            {
                AppComboBox.SelectedIndex = appIndex;
            }

            StatePresetComboBox.Items.Clear();
            var stateIndex = -1;
            for (var i = 0; i < SuiteAutomationCatalog.StandardStates.Count; i++)
            {
                var st = SuiteAutomationCatalog.StandardStates[i];
                StatePresetComboBox.Items.Add(new ComboBoxItem { Content = st.DisplayName, Tag = st });
                if (string.Equals(st.StateKey, Settings.StateKey, StringComparison.OrdinalIgnoreCase))
                {
                    stateIndex = i;
                }
            }
            StatePresetComboBox.Items.Add(new ComboBoxItem { Content = "自定义状态键...", Tag = null });
            StatePresetComboBox.SelectedIndex = stateIndex >= 0 ? stateIndex : StatePresetComboBox.Items.Count - 1;

            MatchModeComboBox.SelectedIndex = Settings.MatchMode == 1 ? 1 : 0;
            StateKeyBox.Text = Settings.StateKey;
            ExpectedValueBox.Text = Settings.ExpectedValue;

            RefreshValuePresets(stateIndex >= 0 ? SuiteAutomationCatalog.StandardStates[stateIndex] : null);
        }
        finally
        {
            _loading = false;
        }
    }

    private void RefreshValuePresets(SuiteStatePreset? preset)
    {
        ValuePresetComboBox.Items.Clear();
        if (preset is null)
        {
            ValuePresetComboBox.IsVisible = false;
            CustomInputPanel.IsVisible = true;
            return;
        }

        ValuePresetComboBox.IsVisible = true;
        var matchedValueIndex = -1;
        for (var i = 0; i < preset.ValuePresets.Count; i++)
        {
            var vp = preset.ValuePresets[i];
            ValuePresetComboBox.Items.Add(new ComboBoxItem { Content = vp.DisplayName, Tag = vp.Value });
            if (string.Equals(vp.Value, Settings.ExpectedValue, StringComparison.OrdinalIgnoreCase))
            {
                matchedValueIndex = i;
            }
        }
        ValuePresetComboBox.Items.Add(new ComboBoxItem { Content = "自定义值...", Tag = null });

        if (matchedValueIndex >= 0)
        {
            ValuePresetComboBox.SelectedIndex = matchedValueIndex;
            CustomInputPanel.IsVisible = false;
        }
        else if (string.IsNullOrWhiteSpace(Settings.ExpectedValue) && preset.ValuePresets.Count > 0)
        {
            ValuePresetComboBox.SelectedIndex = 0;
            Settings.ExpectedValue = preset.ValuePresets[0].Value;
            ExpectedValueBox.Text = Settings.ExpectedValue;
            CustomInputPanel.IsVisible = false;
        }
        else
        {
            ValuePresetComboBox.SelectedIndex = ValuePresetComboBox.Items.Count - 1;
            CustomInputPanel.IsVisible = true;
        }
    }

    private void OnAppChanged()
    {
        if (_loading) return;
        if (AppComboBox.SelectedItem is ComboBoxItem { Tag: string appId })
        {
            Settings.AppId = appId;
        }
    }

    private void OnStatePresetChanged()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            if (StatePresetComboBox.SelectedItem is ComboBoxItem { Tag: SuiteStatePreset preset })
            {
                Settings.StateKey = preset.StateKey;
                StateKeyBox.Text = preset.StateKey;
                if (preset.ValuePresets.Count > 0 &&
                    !preset.ValuePresets.Any(v => string.Equals(v.Value, Settings.ExpectedValue, StringComparison.OrdinalIgnoreCase)))
                {
                    Settings.ExpectedValue = preset.ValuePresets[0].Value;
                    ExpectedValueBox.Text = Settings.ExpectedValue;
                }

                RefreshValuePresets(preset);
            }
            else
            {
                RefreshValuePresets(null);
            }
        }
        finally
        {
            _loading = false;
        }
    }

    private void OnMatchModeChanged()
    {
        if (_loading) return;
        Settings.MatchMode = MatchModeComboBox.SelectedIndex == 1 ? 1 : 0;
    }

    private void OnValuePresetChanged()
    {
        if (_loading) return;
        if (ValuePresetComboBox.SelectedItem is ComboBoxItem { Tag: string value })
        {
            _loading = true;
            try
            {
                Settings.ExpectedValue = value;
                ExpectedValueBox.Text = value;
                CustomInputPanel.IsVisible = false;
            }
            finally
            {
                _loading = false;
            }
        }
        else
        {
            CustomInputPanel.IsVisible = true;
        }
    }

    private void OnCustomStateKeyEdited()
    {
        if (_loading) return;
        Settings.StateKey = StateKeyBox.Text?.Trim() ?? string.Empty;
    }

    private void OnCustomValueEdited()
    {
        if (_loading) return;
        Settings.ExpectedValue = ExpectedValueBox.Text?.Trim() ?? string.Empty;
    }
}
