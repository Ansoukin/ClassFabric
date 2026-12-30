using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using ClassIsland.Suite.Protocol.Models;
using ClassIsland.Suite.Ui.Icons;
using FluentAvalonia.UI.Controls;

namespace ClassIsland.Suite.Ui.Controls;

public sealed class SuiteSettingChangedEventArgs(string key, JsonElement value) : EventArgs
{
    public string Key { get; } = key;
    public JsonElement Value { get; } = value;
}

public sealed class SuiteActionInvokedEventArgs(string actionKey) : EventArgs
{
    public string ActionKey { get; } = actionKey;
}

/// <summary>
/// 面向 <see cref="SuiteSettingsSchema"/> 的声明式 FluentAvalonia 3.0 渲染器，
/// 支持全部 7 种标准控件原语：toggle、slider、select、color、text_multiline、action_button 与多级确认解锁区。
/// </summary>
public partial class SuiteSettingsRendererControl : UserControl
{
    private SuiteSettingsSchema? _schema;
    private Dictionary<string, JsonElement> _values = new(StringComparer.Ordinal);
    private string _languageCode = SuiteUiResources.DefaultLanguageCode;
    private IReadOnlySet<string>? _hiddenKeys;
    private bool _useTabbedSections;
    private string? _selectedSectionId;
    private bool _isSuppressingEvents;
    private readonly List<DispatcherTimer> _activeDebounceTimers = [];

    /// <summary>
    /// 供宿主隐藏由宿主统一接管的配置键（例如窗口层叠策略），避免同一设置页出现重复控件。
    /// </summary>
    public IReadOnlySet<string>? HiddenKeys
    {
        get => _hiddenKeys;
        set
        {
            _hiddenKeys = value;
            if (_schema is not null)
            {
                Rebuild();
            }
        }
    }

    /// <summary>
    /// 启用分组标签页模式：多个分组时在顶部展示切换栏，避免长表单把设置页拉得过长。
    /// </summary>
    public bool UseTabbedSections
    {
        get => _useTabbedSections;
        set
        {
            if (_useTabbedSections == value)
            {
                return;
            }

            _useTabbedSections = value;
            if (_schema is not null)
            {
                Rebuild();
            }
        }
    }

    public event EventHandler<SuiteSettingChangedEventArgs>? SettingValueChanged;
    public event EventHandler<SuiteActionInvokedEventArgs>? ActionInvoked;

    public SuiteSettingsRendererControl()
    {
        InitializeComponent();
    }

    public void Load(
        SuiteSettingsSchema schema,
        IReadOnlyDictionary<string, JsonElement>? values,
        string? languageCode = null)
    {
        _schema = schema ?? throw new ArgumentNullException(nameof(schema));
        _values = values is null
            ? new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            : new Dictionary<string, JsonElement>(values, StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(languageCode))
        {
            _languageCode = SuiteUiResources.NormalizeLanguageCode(languageCode);
        }

        Rebuild();
    }

    public void UpdateValues(IReadOnlyDictionary<string, JsonElement> values)
    {
        _values = new Dictionary<string, JsonElement>(values, StringComparer.Ordinal);
        Rebuild();
    }

    public void UpdateLanguage(string? languageCode)
    {
        var normalized = SuiteUiResources.NormalizeLanguageCode(languageCode);
        if (string.Equals(_languageCode, normalized, StringComparison.Ordinal))
        {
            return;
        }

        _languageCode = normalized;
        Rebuild();
    }

    private void Rebuild()
    {
        StopDebounceTimers();
        _isSuppressingEvents = true;
        try
        {
            RootPanel.Children.Clear();
            if (_schema is null)
            {
                return;
            }

            var visibleSections = _schema.Sections
                .Select(s => (Section: s, Items: FilterVisibleItems(s)))
                .Where(pair => pair.Items.Count > 0)
                .ToList();

            if (visibleSections.Count == 0)
            {
                return;
            }

            if (_useTabbedSections && visibleSections.Count > 1)
            {
                RootPanel.Spacing = 12;
                var activeIndex = visibleSections.FindIndex(pair =>
                    string.Equals(pair.Section.Id, _selectedSectionId, StringComparison.Ordinal));
                if (activeIndex < 0)
                {
                    activeIndex = 0;
                    _selectedSectionId = visibleSections[0].Section.Id;
                }

                RootPanel.Children.Add(BuildSectionTabStrip(visibleSections, activeIndex));
                var active = visibleSections[activeIndex];
                RootPanel.Children.Add(BuildSectionContent(active.Section, active.Items, showSectionTitle: false));
                return;
            }

            RootPanel.Spacing = 16;
            foreach (var (section, items) in visibleSections)
            {
                RootPanel.Children.Add(BuildSectionContent(section, items, showSectionTitle: true));
            }
        }
        finally
        {
            _isSuppressingEvents = false;
        }
    }

    private void StopDebounceTimers()
    {
        foreach (var timer in _activeDebounceTimers)
        {
            timer.Stop();
        }
        _activeDebounceTimers.Clear();
    }

    private List<SuiteSettingsItem> FilterVisibleItems(SuiteSettingsSection section) =>
        _hiddenKeys is { Count: > 0 }
            ? section.Items.Where(i => !_hiddenKeys.Contains(i.Key)).ToList()
            : section.Items.ToList();

    private Control BuildSectionTabStrip(
        IReadOnlyList<(SuiteSettingsSection Section, List<SuiteSettingsItem> Items)> visibleSections,
        int activeIndex)
    {
        var wrap = new WrapPanel
        {
            Orientation = Orientation.Horizontal
        };

        for (var i = 0; i < visibleSections.Count; i++)
        {
            var section = visibleSections[i].Section;
            var isSelected = i == activeIndex;
            var label = SuiteUiResources.ResolveLocalizedText(section.Title, _languageCode, section.Id);

            var button = new Button
            {
                Content = label,
                Padding = new Thickness(14, 6),
                MinHeight = 32,
                Margin = new Thickness(0, 0, 4, 0),
                CornerRadius = new CornerRadius(5),
                FontSize = 13,
                FontWeight = isSelected ? FontWeight.SemiBold : FontWeight.Normal,
                BorderThickness = new Thickness(isSelected ? 1 : 0),
                Opacity = isSelected ? 1.0 : 0.78
            };

            if (isSelected)
            {
                button.Bind(Button.BackgroundProperty, button.GetResourceObservable("CardBackgroundFillColorDefaultBrush"));
                button.Bind(Button.BorderBrushProperty, button.GetResourceObservable("CardStrokeColorDefaultBrush"));
            }
            else
            {
                button.Background = Brushes.Transparent;
                button.BorderBrush = Brushes.Transparent;
            }

            var targetId = section.Id;
            button.Click += (_, _) =>
            {
                if (string.Equals(_selectedSectionId, targetId, StringComparison.Ordinal))
                {
                    return;
                }

                _selectedSectionId = targetId;
                Rebuild();
            };

            wrap.Children.Add(button);
        }

        var stripHost = new Border
        {
            Padding = new Thickness(4),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Child = wrap
        };
        stripHost.Bind(Border.BackgroundProperty, stripHost.GetResourceObservable("ControlFillColorSecondaryBrush"));
        stripHost.Bind(Border.BorderBrushProperty, stripHost.GetResourceObservable("CardStrokeColorDefaultBrush"));
        return stripHost;
    }

    private Control BuildSectionContent(
        SuiteSettingsSection section,
        IReadOnlyList<SuiteSettingsItem> visibleItems,
        bool showSectionTitle)
    {
        var container = new StackPanel { Spacing = 6 };
        if (showSectionTitle)
        {
            var title = SuiteUiResources.ResolveLocalizedText(section.Title, _languageCode, section.Id);
            container.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 15,
                FontWeight = FontWeight.SemiBold,
                Margin = new Thickness(2, 0, 0, 2)
            });
        }

        var description = SuiteUiResources.ResolveLocalizedText(section.Description, _languageCode);
        if (!string.IsNullOrWhiteSpace(description))
        {
            container.Children.Add(new TextBlock
            {
                Text = description,
                FontSize = 12.5,
                Opacity = 0.72,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 0, 0, 4)
            });
        }

        foreach (var item in visibleItems)
        {
            container.Children.Add(BuildItem(item));
        }

        return container;
    }

    private Control BuildItem(SuiteSettingsItem item)
    {
        var title = SuiteUiResources.ResolveLocalizedText(item.Title, _languageCode, item.Key);
        var description = SuiteUiResources.ResolveLocalizedText(item.Description, _languageCode);
        if (!item.HotApply && !string.IsNullOrWhiteSpace(description))
        {
            var restartHint = ResolveBuiltinLabel("restartHint");
            if (!description.Contains(restartHint, StringComparison.OrdinalIgnoreCase))
            {
                description = $"{description} {restartHint}";
            }
        }

        return item.Type.ToLowerInvariant() switch
        {
            "toggle" => BuildToggleItem(item, title, description),
            "slider" => BuildSliderItem(item, title, description),
            "select" => BuildSelectItem(item, title, description),
            "color" => BuildColorItem(item, title, description),
            "text_multiline" => BuildMultilineTextItem(item, title, description),
            "action_button" => BuildActionButtonItem(item, title, description),
            "danger_gated_section" => BuildDangerGatedSection(item, title, description),
            _ => BuildFallbackItem(item, title, description)
        };
    }

    private Control BuildToggleItem(SuiteSettingsItem item, string title, string description)
    {
        var toggle = new ToggleSwitch
        {
            IsChecked = GetBoolValue(item),
            VerticalAlignment = VerticalAlignment.Center
        };
        toggle.IsCheckedChanged += (_, _) =>
        {
            if (_isSuppressingEvents) return;
            EmitValue(item.Key, JsonSerializer.SerializeToElement(toggle.IsChecked == true));
        };

        return CreateCardRow(title, description, toggle);
    }

    private Control BuildSliderItem(SuiteSettingsItem item, string title, string description)
    {
        var min = item.Minimum ?? 0;
        var max = item.Maximum ?? 100;
        var step = item.Step is > 0 ? item.Step.Value : 1;
        var current = Math.Clamp(GetDoubleValue(item, min), min, max);

        var readout = new TextBlock
        {
            Text = current.ToString("0.##", CultureInfo.InvariantCulture),
            VerticalAlignment = VerticalAlignment.Center,
            MinWidth = 40,
            TextAlignment = TextAlignment.Right
        };

        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            TickFrequency = step,
            IsSnapToTickEnabled = item.Step is > 0,
            Value = current,
            Width = 180,
            VerticalAlignment = VerticalAlignment.Center
        };
        // 防抖推送避免连续拖动产生高频跨进程配置写入风暴，同时保持数值文本实时跟随。
        var debounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        debounceTimer.Tick += (_, _) =>
        {
            debounceTimer.Stop();
            if (_isSuppressingEvents) return;
            EmitValue(item.Key, JsonSerializer.SerializeToElement(Math.Round(slider.Value, 4)));
        };
        _activeDebounceTimers.Add(debounceTimer);

        slider.PropertyChanged += (_, args) =>
        {
            if (args.Property != Slider.ValueProperty) return;
            readout.Text = slider.Value.ToString("0.##", CultureInfo.InvariantCulture);
            if (_isSuppressingEvents) return;
            debounceTimer.Stop();
            debounceTimer.Start();
        };

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center
        };
        right.Children.Add(slider);
        right.Children.Add(readout);

        return CreateCardRow(title, description, right);
    }

    private Control BuildSelectItem(SuiteSettingsItem item, string title, string description)
    {
        var options = item.Options ?? [];
        var current = GetStringValue(item);
        var combo = new ComboBox
        {
            MinWidth = 180,
            VerticalAlignment = VerticalAlignment.Center
        };

        var selectedIndex = -1;
        for (var i = 0; i < options.Count; i++)
        {
            var opt = options[i];
            var label = SuiteUiResources.ResolveLocalizedText(opt.Label, _languageCode, opt.Value);
            combo.Items.Add(new ComboBoxItem { Content = label, Tag = opt.Value });
            if (string.Equals(opt.Value, current, StringComparison.Ordinal))
            {
                selectedIndex = i;
            }
        }

        if (selectedIndex >= 0)
        {
            combo.SelectedIndex = selectedIndex;
        }
        else if (combo.Items.Count > 0)
        {
            combo.SelectedIndex = 0;
        }

        combo.SelectionChanged += (_, _) =>
        {
            if (_isSuppressingEvents) return;
            if (combo.SelectedItem is ComboBoxItem { Tag: string selectedValue })
            {
                EmitValue(item.Key, JsonSerializer.SerializeToElement(selectedValue));
            }
        };

        return CreateCardRow(title, description, combo);
    }

    private Control BuildColorItem(SuiteSettingsItem item, string title, string description)
    {
        var raw = GetStringValue(item, "#FF00A4EF");
        var initialColor = Color.TryParse(raw, out var parsed) ? parsed : Color.Parse("#FF00A4EF");

        var picker = new ColorPicker
        {
            Color = initialColor,
            VerticalAlignment = VerticalAlignment.Center
        };
        picker.ColorChanged += (_, args) =>
        {
            if (_isSuppressingEvents) return;
            var hex = $"#{args.NewColor.A:X2}{args.NewColor.R:X2}{args.NewColor.G:X2}{args.NewColor.B:X2}";
            EmitValue(item.Key, JsonSerializer.SerializeToElement(hex));
        };

        return CreateCardRow(title, description, picker);
    }

    private Control BuildMultilineTextItem(SuiteSettingsItem item, string title, string description)
    {
        var box = new TextBox
        {
            Text = GetStringValue(item),
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 96,
            MaxHeight = 200
        };

        var saveButton = new Button
        {
            Content = ResolveBuiltinLabel("apply"),
            HorizontalAlignment = HorizontalAlignment.Right,
            Padding = new Thickness(14, 6),
            MinHeight = 32
        };
        saveButton.Click += (_, _) =>
        {
            if (_isSuppressingEvents) return;
            EmitValue(item.Key, JsonSerializer.SerializeToElement(box.Text ?? string.Empty));
        };

        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(BuildTitleHeader(title, description));
        content.Children.Add(box);
        content.Children.Add(saveButton);

        return WrapCard(content);
    }

    private Control BuildActionButtonItem(SuiteSettingsItem item, string title, string description)
    {
        var button = new Button
        {
            Content = title,
            Padding = new Thickness(14, 7),
            MinHeight = 34,
            VerticalAlignment = VerticalAlignment.Center
        };
        button.Click += (_, _) => ActionInvoked?.Invoke(this, new SuiteActionInvokedEventArgs(item.Key));

        return CreateCardRow(title, description, button);
    }

    private Control BuildDangerGatedSection(SuiteSettingsItem item, string title, string description)
    {
        var confirmPrompts = item.ConfirmSteps is { Count: > 0 }
            ? item.ConfirmSteps
            : new List<IReadOnlyDictionary<string, string>>
            {
                new Dictionary<string, string>
                {
                    ["zh-Hans"] = "此区域包含高级选项，请确认继续（第 1/3 步）",
                    ["zh-Hant"] = "此區域包含進階選項，請確認繼續（第 1/3 步）",
                    ["en"] = "This section contains advanced options. Confirm to continue (Step 1/3)"
                },
                new Dictionary<string, string>
                {
                    ["zh-Hans"] = "修改这些选项可能影响课堂体验，请再次确认（第 2/3 步）",
                    ["zh-Hant"] = "修改這些選項可能影響課堂體驗，請再次確認（第 2/3 步）",
                    ["en"] = "Changing these options may affect classroom experience. Confirm again (Step 2/3)"
                },
                new Dictionary<string, string>
                {
                    ["zh-Hans"] = "最后确认：解锁并显示高级选项（第 3/3 步）",
                    ["zh-Hant"] = "最後確認：解鎖並顯示進階選項（第 3/3 步）",
                    ["en"] = "Final confirmation: unlock and reveal options (Step 3/3)"
                }
            };

        var currentStep = 0;
        var root = new StackPanel { Spacing = 10 };

        var headerRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center
        };
        headerRow.Children.Add(new TextBlock
        {
            FontFamily = SuiteUiResources.FluentIconsFontFamily,
            Text = FluentIcons.ShieldErrorRegular,
            FontSize = 18,
            VerticalAlignment = VerticalAlignment.Center
        });
        headerRow.Children.Add(BuildTitleHeader(title, description));
        root.Children.Add(headerRow);

        var hasChildren = item.Children is { Count: > 0 };
        var isSelfToggleAlreadyEnabled = !hasChildren && GetBoolValue(item);

        var warningBar = new FAInfoBar
        {
            Severity = FAInfoBarSeverity.Warning,
            IsOpen = true,
            IsClosable = false,
            IsVisible = !isSelfToggleAlreadyEnabled,
            Message = SuiteUiResources.ResolveLocalizedText(confirmPrompts[0], _languageCode)
        };
        root.Children.Add(warningBar);

        var childrenPanel = new StackPanel
        {
            Spacing = 8,
            IsVisible = isSelfToggleAlreadyEnabled
        };
        if (hasChildren)
        {
            foreach (var child in item.Children!)
            {
                childrenPanel.Children.Add(BuildItem(child));
            }
        }
        else
        {
            var selfToggle = new ToggleSwitch
            {
                IsChecked = GetBoolValue(item),
                VerticalAlignment = VerticalAlignment.Center
            };
            selfToggle.IsCheckedChanged += (_, _) =>
            {
                if (_isSuppressingEvents) return;
                EmitValue(item.Key, JsonSerializer.SerializeToElement(selfToggle.IsChecked == true));
            };

            var toggleRow = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*, Auto"),
                ColumnSpacing = 16
            };
            var toggleLabel = new TextBlock
            {
                Text = ResolveBuiltinLabel("gatedToggleLabel"),
                FontSize = 13.5,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumn(toggleLabel, 0);
            Grid.SetColumn(selfToggle, 1);
            toggleRow.Children.Add(toggleLabel);
            toggleRow.Children.Add(selfToggle);
            childrenPanel.Children.Add(toggleRow);
        }

        var unlockButton = new Button
        {
            Content = ResolveBuiltinLabel("confirmStep", 1, confirmPrompts.Count),
            Padding = new Thickness(14, 7),
            MinHeight = 34,
            HorizontalAlignment = HorizontalAlignment.Left,
            IsVisible = !isSelfToggleAlreadyEnabled
        };
        unlockButton.Click += (_, _) =>
        {
            currentStep++;
            if (currentStep >= confirmPrompts.Count)
            {
                warningBar.IsVisible = false;
                unlockButton.IsVisible = false;
                childrenPanel.IsVisible = true;
            }
            else
            {
                warningBar.Message = SuiteUiResources.ResolveLocalizedText(confirmPrompts[currentStep], _languageCode);
                unlockButton.Content = ResolveBuiltinLabel("confirmStep", currentStep + 1, confirmPrompts.Count);
            }
        };

        root.Children.Add(unlockButton);
        root.Children.Add(childrenPanel);
        return WrapCard(root);
    }

    private static Control BuildFallbackItem(SuiteSettingsItem item, string title, string description)
    {
        var label = new TextBlock
        {
            Text = $"[{item.Type}]",
            Opacity = 0.6,
            VerticalAlignment = VerticalAlignment.Center
        };
        return CreateCardRow(title, description, label);
    }

    private static Control CreateCardRow(string title, string description, Control rightControl)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, Auto"),
            ColumnSpacing = 16
        };

        var header = BuildTitleHeader(title, description);
        header.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(header, 0);
        Grid.SetColumn(rightControl, 1);

        grid.Children.Add(header);
        grid.Children.Add(rightControl);
        return WrapCard(grid);
    }

    private static StackPanel BuildTitleHeader(string title, string description)
    {
        var stack = new StackPanel { Spacing = 2 };
        stack.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 14,
            TextWrapping = TextWrapping.Wrap
        });
        if (!string.IsNullOrWhiteSpace(description))
        {
            stack.Children.Add(new TextBlock
            {
                Text = description,
                FontSize = 12,
                Opacity = 0.68,
                TextWrapping = TextWrapping.Wrap
            });
        }

        return stack;
    }

    private static Border WrapCard(Control content)
    {
        var border = new Border
        {
            Padding = new Thickness(14, 10),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            Child = content
        };
        border.Bind(Border.BackgroundProperty, border.GetResourceObservable("CardBackgroundFillColorDefaultBrush"));
        border.Bind(Border.BorderBrushProperty, border.GetResourceObservable("CardStrokeColorDefaultBrush"));
        return border;
    }

    private void EmitValue(string key, JsonElement value)
    {
        _values[key] = value;
        SettingValueChanged?.Invoke(this, new SuiteSettingChangedEventArgs(key, value));
    }

    private bool GetBoolValue(SuiteSettingsItem item)
    {
        if (TryGetRawValue(item, out var raw))
        {
            if (raw.ValueKind == JsonValueKind.True) return true;
            if (raw.ValueKind == JsonValueKind.False) return false;
        }

        return false;
    }

    private double GetDoubleValue(SuiteSettingsItem item, double fallback)
    {
        if (TryGetRawValue(item, out var raw) && raw.ValueKind == JsonValueKind.Number && raw.TryGetDouble(out var number))
        {
            return number;
        }

        return fallback;
    }

    private string GetStringValue(SuiteSettingsItem item, string fallback = "")
    {
        if (TryGetRawValue(item, out var raw))
        {
            if (raw.ValueKind == JsonValueKind.String)
            {
                return raw.GetString() ?? fallback;
            }

            return raw.GetRawText();
        }

        return fallback;
    }

    private bool TryGetRawValue(SuiteSettingsItem item, out JsonElement value)
    {
        if (_values.TryGetValue(item.Key, out value))
        {
            return true;
        }

        if (item.DefaultValue is { } def && def.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
        {
            value = def;
            return true;
        }

        value = default;
        return false;
    }

    private string ResolveBuiltinLabel(string id, int step = 0, int total = 0) => (id, _languageCode) switch
    {
        ("apply", "en") => "Save",
        ("apply", "zh-Hant") => "套用",
        ("apply", _) => "保存",
        ("confirmStep", "en") => $"Confirm ({step}/{total})",
        ("confirmStep", "zh-Hant") => $"確認繼續（{step}/{total}）",
        ("confirmStep", _) => $"确认继续（{step}/{total}）",
        ("gatedToggleLabel", "en") => "Enable this option",
        ("gatedToggleLabel", "zh-Hant") => "啟用此進階開關",
        ("gatedToggleLabel", _) => "启用此高级开关",
        ("restartHint", "en") => "(Takes effect after restarting the app)",
        ("restartHint", "zh-Hant") => "（重新啟動該應用後生效）",
        ("restartHint", _) => "（重启对应应用后生效）",
        _ => id
    };
}
