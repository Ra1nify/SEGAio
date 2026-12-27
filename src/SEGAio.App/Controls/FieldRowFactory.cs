using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SEGAio.Core.Ini;
using SEGAio.Models;
using SEGAio.Pages;
using SEGAio.Services;
using Windows.Storage.Pickers;
using Windows.System;

namespace SEGAio.Controls;

/// <summary>单个字段当前值的可变绑定盒；Changed 在 UI 线程触发（控件回调即 UI 线程）。</summary>
public sealed class FieldState
{
    private string _value;

    public FieldState(string initial) => _value = initial ?? "";

    public string Value => _value;

    public event Action<string>? Changed;

    public void SetValue(string value)
    {
        value ??= "";
        if (string.Equals(_value, value, StringComparison.Ordinal)) return;
        _value = value;
        Changed?.Invoke(value);
    }
}

/// <summary>建行上下文：项目路径（模板默认徽标/校验/相对路径换算）、相对模式、变更回调。</summary>
public sealed class FieldRowContext
{
    public string? ProjectPath { get; init; }
    public bool IsGlobalRelative { get; init; }
}

/// <summary>
/// 描述符 → 控件工厂（移植自 Flutter SettingField / SwitchField / VkKeyRow）：
/// Text→TextBox（IsNumber→NumberBox、SliderRange→Slider、Presets→预置下拉+TextBox）、
/// Path→TextBox+选择按钮（FolderPicker 选目录 / FileOpenPicker 选 dll/文件）、
/// Toggle→ToggleSwitch、Combo→ComboBox、Vk→只读 TextBox + 键名徽章 + 扫描按钮。
/// 每行在 Label 右侧按 IniReader.PeekIsCommented 显示「模板默认」徽标（与 Flutter 一致，
/// 需先由页面 LoadAsync 填充缓存）。行根元素 Tag = CatalogField，供页面统一刷新可见性。
/// </summary>
public static class FieldRowFactory
{
    public static FrameworkElement CreateRow(CatalogField field, FieldState state, FieldRowContext ctx)
    {
        var def = field.Def;
        var body = new StackPanel { Spacing = 2 };
        body.Children.Add(BuildMainRow(field, state, ctx));
        if (field.Validator is not null)
        {
            var err = new TextBlock
            {
                FontSize = 12,
                Foreground = ThemeBrushes.Get("SystemFillColorCriticalBrush"),
                Visibility = Visibility.Collapsed,
            };
            void Validate()
            {
                string? msg;
                try { msg = field.Validator(state.Value, ctx.ProjectPath); }
                catch { msg = null; }
                err.Text = msg ?? "";
                err.Visibility = msg is null ? Visibility.Collapsed : Visibility.Visible;
            }
            state.Changed += _ => Validate();
            Validate();
            body.Children.Add(err);
        }
        body.Tag = field;
        return body;
    }

    private static FrameworkElement BuildMainRow(CatalogField field, FieldState state, FieldRowContext ctx)
    {
        var def = field.Def;
        var grid = new Grid { ColumnSpacing = 16 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(7, GridUnitType.Star) });

        var label = BuildLabel(field, ctx);
        Grid.SetColumn(label, 0);
        grid.Children.Add(label);

        var editor = def.Kind switch
        {
            FieldKind.Toggle => BuildToggle(state),
            FieldKind.Combo => BuildCombo(field, state),
            FieldKind.Vk => BuildVkRow(state),
            FieldKind.Path => BuildPathRow(field, state, ctx),
            _ => BuildTextFamily(field, state),
        };
        editor.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(editor, 1);
        grid.Children.Add(editor);
        return grid;
    }

    /// <summary>Label + 「模板默认」徽标（SettingField._buildLabel 的等价实现）。</summary>
    private static FrameworkElement BuildLabel(CatalogField field, FieldRowContext ctx)
    {
        var def = field.Def;
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        panel.Children.Add(new TextBlock
        {
            Text = def.Label,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        });

        var showBadge = false;
        if (ctx.ProjectPath is not null)
        {
            try { showBadge = IniReader.PeekIsCommented(ctx.ProjectPath, def.Section, def.Key) ?? false; }
            catch { showBadge = false; }
        }
        if (showBadge)
        {
            var badge = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 1, 5, 1),
                VerticalAlignment = VerticalAlignment.Center,
            };
            try { badge.BorderBrush = ThemeBrushes.Get("AccentFillColorDefaultBrush"); }
            catch { /* 主题资源缺失时用默认边框，避免整行创建失败 */ }
            badge.Child = new TextBlock
            {
                Text = "模板默认",
                FontSize = 10,
                Foreground = ThemeBrushes.Get("AccentTextFillColorPrimaryBrush"),
            };
            panel.Children.Add(badge);
        }
        return panel;
    }

    private static FrameworkElement BuildToggle(FieldState state)
    {
        var sw = new ToggleSwitch
        {
            IsOn = state.Value == "1",
            MinWidth = 0,
        };
        sw.Toggled += (_, _) => state.SetValue(sw.IsOn ? "1" : "0");
        state.Changed += v =>
        {
            var on = v == "1";
            if (sw.IsOn != on) sw.IsOn = on;
        };
        return sw;
    }

    private static FrameworkElement BuildCombo(CatalogField field, FieldState state)
    {
        var options = field.ComboOptions
            ?? (field.Def.Options ?? []).Select(o => (o, o)).ToArray();
        var combo = new ComboBox { MinWidth = 160 };
        foreach (var (value, label) in options)
        {
            combo.Items.Add(new ComboBoxItem { Content = label, Tag = value });
        }
        void SyncFromState()
        {
            object? selected = null;
            foreach (var item in combo.Items)
            {
                if (item is ComboBoxItem ci && string.Equals(ci.Tag as string, state.Value, StringComparison.Ordinal))
                {
                    selected = ci;
                    break;
                }
            }
            if (!ReferenceEquals(combo.SelectedItem, selected)) combo.SelectedItem = selected;
        }
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedItem is ComboBoxItem ci && ci.Tag is string v)
                state.SetValue(v);
        };
        state.Changed += _ => SyncFromState();
        SyncFromState();
        return combo;
    }

    private static FrameworkElement BuildVkRow(FieldState state)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var box = new TextBox
        {
            IsReadOnly = true,
            Text = state.Value,
            MinWidth = 90,
        };
        var badge = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            MinWidth = 80,
            Padding = new Thickness(8, 6, 8, 6),
            Child = new TextBlock
            {
                Text = VkNameFromHex(state.Value),
                TextAlignment = TextAlignment.Center,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Foreground = ThemeBrushes.Get("AccentTextFillColorPrimaryBrush"),
            },
        };
        var badgeText = (TextBlock)badge.Child;
        var scan = new Button { Content = "扫描" };
        scan.Click += (_, _) => BeginVkCapture(state, scan);
        state.Changed += v =>
        {
            if (box.Text != v) box.Text = v;
            badgeText.Text = VkNameFromHex(v);
        };
        panel.Children.Add(box);
        panel.Children.Add(badge);
        panel.Children.Add(scan);
        return panel;
    }

    // Vk 捕获：点击后挂一次性窗口 KeyDown，下一次按键生效（Spike 简化，与 Flutter
    // HardwareKeyboard 一次性 handler 语义一致）；Esc 取消。
    private static (UIElement Host, KeyEventHandler Handler, Button Button)? _capture;

    private static void BeginVkCapture(FieldState state, Button button)
    {
        CancelCapture();
        UIElement? host = App.Window?.Content as UIElement;
        if (host is null) return;
        var original = button.Content;
        KeyEventHandler handler = null!;
        handler = (_, args) =>
        {
            EndCapture(host, handler);
            if (ReferenceEquals(_capture?.Handler, handler)) _capture = null;
            button.Content = original;
            if (args.Key == VirtualKey.Escape) return;
            args.Handled = true;
            var vk = (int)args.Key;
            var hex = $"0x{vk:X2}";
            state.SetValue(hex);
        };
        _capture = (host, handler, button);
        button.Content = "按下任意键…";
        host.KeyDown += handler;
    }

    private static void EndCapture(UIElement host, KeyEventHandler handler)
    {
        try { host.KeyDown -= handler; } catch { /* 已卸载则吞掉 */ }
    }

    private static void CancelCapture()
    {
        if (_capture is not { } cap) return;
        EndCapture(cap.Host, cap.Handler);
        cap.Button.Content = "扫描";
        _capture = null;
    }

    private static FrameworkElement BuildTextFamily(CatalogField field, FieldState state)
    {
        if (field.Presets is not null)
        {
            // dns.default：预置下拉在左、自由输入框在右；选预置即填值，Custom 时保留手输值。
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var combo = new ComboBox { MinWidth = 140 };
            string selectedPreset = "Custom";
            foreach (var (name, value) in field.Presets)
            {
                combo.Items.Add(new ComboBoxItem { Content = name, Tag = value });
                if (string.Equals(value, state.Value, StringComparison.Ordinal) && value.Length > 0)
                    selectedPreset = name;
            }
            var box = new TextBox { Text = state.Value, MinWidth = 180 };
            void SyncCombo()
            {
                foreach (var item in combo.Items)
                {
                    if (item is ComboBoxItem ci &&
                        string.Equals(ci.Content as string, selectedPreset, StringComparison.Ordinal))
                    {
                        if (!ReferenceEquals(combo.SelectedItem, ci)) combo.SelectedItem = ci;
                        break;
                    }
                }
            }
            combo.SelectionChanged += (_, _) =>
            {
                if (combo.SelectedItem is not ComboBoxItem ci) return;
                var name = ci.Content as string ?? "";
                selectedPreset = name;
                if (ci.Tag is string v && v.Length > 0)
                {
                    if (box.Text != v) box.Text = v;
                    state.SetValue(v);
                }
            };
            box.TextChanged += (_, _) => state.SetValue(box.Text);
            state.Changed += v =>
            {
                if (box.Text != v) box.Text = v;
                foreach (var (name, value) in field.Presets)
                {
                    if (value.Length > 0 && string.Equals(value, v, StringComparison.Ordinal))
                    {
                        selectedPreset = name;
                        SyncCombo();
                        break;
                    }
                }
            };
            SyncCombo();
            panel.Children.Add(combo);
            panel.Children.Add(box);
            return panel;
        }

        if (field.SliderRange is { } range)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var slider = new Slider
            {
                Minimum = range.Min,
                Maximum = range.Max,
                StepFrequency = 1,
                MinWidth = 220,
                Value = ParseSlider(state.Value, range.Min),
            };
            var valueText = new TextBlock
            {
                Text = ((int)slider.Value).ToString(),
                VerticalAlignment = VerticalAlignment.Center,
                MinWidth = 36,
            };
            slider.ValueChanged += (_, e) =>
            {
                var v = ((int)Math.Round(e.NewValue)).ToString();
                valueText.Text = v;
                state.SetValue(v);
            };
            state.Changed += v =>
            {
                var parsed = ParseSlider(v, range.Min);
                if (Math.Abs(slider.Value - parsed) > 0.001) slider.Value = parsed;
                valueText.Text = ((int)parsed).ToString();
            };
            panel.Children.Add(slider);
            panel.Children.Add(valueText);
            return panel;
        }

        if (field.IsNumber)
        {
            var nb = new NumberBox
            {
                Minimum = field.Min,
                Maximum = field.Max,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
                MinWidth = 140,
                Value = ParseNumber(state.Value),
            };
            nb.ValueChanged += (_, _) =>
            {
                if (double.IsNaN(nb.Value)) return;
                state.SetValue(((long)Math.Round(nb.Value)).ToString());
            };
            state.Changed += v =>
            {
                var parsed = ParseNumber(v);
                if (Math.Abs(nb.Value - parsed) > 0.001) nb.Value = parsed;
            };
            return nb;
        }

        var textBox = new TextBox { Text = state.Value };
        textBox.TextChanged += (_, _) => state.SetValue(textBox.Text);
        state.Changed += v =>
        {
            if (textBox.Text != v) textBox.Text = v;
        };
        return textBox;
    }

    private static FrameworkElement BuildPathRow(CatalogField field, FieldState state, FieldRowContext ctx)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var box = new TextBox { Text = state.Value, MinWidth = 220 };
        box.TextChanged += (_, _) => state.SetValue(box.Text);
        state.Changed += v =>
        {
            if (box.Text != v) box.Text = v;
        };
        var pick = new Button { Content = "选择…" };
        pick.Click += async (_, _) =>
        {
            try
            {
                var picked = field.Picker == FieldPickerKind.Folder
                    ? await PickFolderAsync()
                    : await PickFileAsync(field.Picker == FieldPickerKind.FileDll);
                if (picked is null) return;
                var stored = FormatPickedPath(picked, ctx);
                if (box.Text != stored) box.Text = stored;
                state.SetValue(stored);
            }
            catch
            {
                // 选择器失败按约定吞掉，不让页面崩溃
            }
        };
        panel.Children.Add(box);
        panel.Children.Add(pick);
        return panel;
    }

    private static string FormatPickedPath(string picked, FieldRowContext ctx)
    {
        if (ctx.IsGlobalRelative && !string.IsNullOrEmpty(ctx.ProjectPath))
        {
            try { return Path.GetRelativePath(ctx.ProjectPath!, picked); }
            catch { return picked; }
        }
        try { return Path.GetFullPath(picked); }
        catch { return picked; }
    }

    private static async Task<string?> PickFolderAsync()
    {
        var picker = new FolderPicker();
        try { WinRT.Interop.InitializeWithWindow.Initialize(picker, App.WindowHandle); }
        catch { return null; }
        picker.SuggestedStartLocation = PickerLocationId.ComputerFolder;
        picker.FileTypeFilter.Add("*");
        var folder = await picker.PickSingleFolderAsync();
        return folder?.Path;
    }

    private static async Task<string?> PickFileAsync(bool dllOnly)
    {
        var picker = new FileOpenPicker();
        try { WinRT.Interop.InitializeWithWindow.Initialize(picker, App.WindowHandle); }
        catch { return null; }
        picker.SuggestedStartLocation = PickerLocationId.ComputerFolder;
        picker.FileTypeFilter.Add(dllOnly ? ".dll" : "*");
        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    private static double ParseNumber(string value) =>
        long.TryParse(value, out var n) ? n : 0;

    private static double ParseSlider(string value, double fallback) =>
        long.TryParse(value, out var n) ? n : fallback;

    /// <summary>与 Flutter VKMapper.parse 一致：hex → 显示名（specialNames 表平移自 vk_lib.dart）。</summary>
    public static string VkNameFromHex(string? hex)
    {
        if (string.IsNullOrEmpty(hex) || !hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(hex, "0x00", StringComparison.OrdinalIgnoreCase))
            return "Not Set";
        try
        {
            var vk = Convert.ToInt32(hex.Substring(2), 16);
            if (SpecialNames.TryGetValue(vk, out var name)) return name;
            if ((vk >= 0x30 && vk <= 0x39) || (vk >= 0x41 && vk <= 0x5A))
                return ((char)vk).ToString();
            return $"Key {hex}";
        }
        catch
        {
            return "Not Set";
        }
    }

    private static readonly Dictionary<int, string> SpecialNames = new()
    {
        [0x08] = "Backspace", [0x09] = "Tab", [0x0D] = "Enter", [0x14] = "Caps Lock",
        [0x1B] = "Esc", [0x20] = "Space", [0x21] = "Page Up", [0x22] = "Page Down",
        [0x23] = "End", [0x24] = "Home", [0x25] = "Left", [0x26] = "Up",
        [0x27] = "Right", [0x28] = "Down", [0x2C] = "Print Screen",
        [0x5B] = "L-Win", [0x5C] = "R-Win", [0x5D] = "Menu Key",
        [0x70] = "F1", [0x71] = "F2", [0x72] = "F3", [0x73] = "F4", [0x74] = "F5",
        [0x75] = "F6", [0x76] = "F7", [0x77] = "F8", [0x78] = "F9", [0x79] = "F10",
        [0x7A] = "F11", [0x7B] = "F12",
        [0x90] = "Num Lock", [0x91] = "Scroll Lock",
        [0xA0] = "L-Shift", [0xA1] = "R-Shift", [0xA2] = "L-Ctrl", [0xA3] = "R-Ctrl",
        [0xA4] = "L-Alt", [0xA5] = "R-Alt",
        [0xAD] = "Mute", [0xAE] = "Vol Down", [0xAF] = "Vol Up",
        [0xB0] = "Next Track", [0xB1] = "Prev Track", [0xB2] = "Stop", [0xB3] = "Play/Pause",
        [0xBA] = "; :", [0xBB] = "= +", [0xBC] = ", <", [0xBD] = "- _", [0xBE] = ". >",
        [0xBF] = "/ ?", [0xC0] = "` ~", [0xDB] = "[ {", [0xDC] = "\\ |", [0xDD] = "] }",
        [0xDE] = "' \"",
        [0x60] = "NumPad0", [0x61] = "NumPad1", [0x62] = "NumPad2", [0x63] = "NumPad3",
        [0x64] = "NumPad4", [0x65] = "NumPad5", [0x66] = "NumPad6", [0x67] = "NumPad7",
        [0x68] = "NumPad8", [0x69] = "NumPad9", [0x6A] = "NumPad*", [0x6B] = "NumPad+",
        [0x6D] = "NumPad-", [0x6E] = "NumPad.", [0x6F] = "NumPad/",
    };
}
