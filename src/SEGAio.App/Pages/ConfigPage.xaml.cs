using System.Diagnostics;
using System.IO.Compression;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SEGAio.Controls;
using SEGAio.Core.Ini;
using SEGAio.Core.Services;
using SEGAio.Models;
using SEGAio.Services;
using Windows.Storage.Pickers;
using Windows.System;

namespace SEGAio.Pages;

/// <summary>
/// 配置管理页（全量版，平移自 lib/pages/config.dart + lib/pages/import_dialog.dart）：
/// 列表页（加载 segatools / Test / Create 三按钮，行菜单含删除、重设默认值、
/// 重跑 Setup、相对/绝对路径切换、静默/伴随覆写开关）+ 详情页（返回脏守卫、
/// ≥900px 锚点导航带脏点、Ctrl+S 保存、标题脏点、底部路径/创建时间栏）+
/// 测试配置页（保存导出 {dataDir}/test/{VARIETY}_TEST.ini）。
/// 字段由 ConfigSectionCatalog 描述符经 FieldRowFactory 动态渲染；
/// 脏检测以进入时的值快照为基线与当前值深比较，保存走 IniWriter 无损合并。
/// </summary>
public sealed partial class ConfigPage : Page
{
    private static string DataDir => DataPaths.DataDir;

    private sealed record RowEntry(CatalogField Field, FieldState State, FrameworkElement Row);

    private readonly ProjectStore _store = ProjectStore.Instance;
    private bool _subscribed;

    private Project? _selected;
    private string? _testVariety;
    private string _detailPath = "";
    private string _gameTypeId = "";
    private bool _detailIsTest;
    private bool _isGlobalRelative;
    private string? _exportPath;
    private bool _isSaving;
    private bool _building;
    private string _searchKeyword = "";

    private readonly Dictionary<string, Dictionary<string, FieldState>> _states = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<RowEntry>> _rowsBySection = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Border> _cardBySection = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Microsoft.UI.Xaml.Shapes.Ellipse> _anchorDots = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, Dictionary<string, string>> _baseline = new(StringComparer.OrdinalIgnoreCase);

    // chuniio-rs 下载区控件（chuniio section 存在时才创建）
    private Button? _rsDownloadButton;
    private ProgressRing? _rsProgressRing;
    private TextBlock? _rsProgressText;
    private TextBlock? _rsVersionText;
    private ComboBox? _rsDeviceCombo;
    private readonly Dictionary<string, List<string>> _deviceFiles = new(StringComparer.OrdinalIgnoreCase);
    private string? _rsVersion;
    private bool _rsDownloading;

    public ConfigPage()
    {
        InitializeComponent();
        // Ctrl+S 保存（KeyboardAccelerator，与 Flutter CallbackShortcuts 一致）
        var saveAccelerator = new KeyboardAccelerator
        {
            Modifiers = VirtualKeyModifiers.Control,
            Key = VirtualKey.S,
        };
        saveAccelerator.Invoked += (sender, args) =>
        {
            _ = sender;
            if (DetailPanel.Visibility == Visibility.Visible && !_isSaving)
            {
                args.Handled = true;
                _ = SaveCurrentAsync();
            }
        };
        KeyboardAccelerators.Add(saveAccelerator);
    }

    // ── 生命周期 ──────────────────────────────────────────────────────

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_subscribed)
        {
            _store.Changed += OnStoreChanged;
            _subscribed = true;
        }
        try
        {
            await _store.LoadAsync(DataDir);
        }
        catch
        {
            // 加载失败按空列表继续显示，不阻塞页面
        }
        RefreshProjectList();
    }

    private void OnStoreChanged(object? sender, EventArgs e)
    {
        DispatcherQueue?.TryEnqueue(RefreshProjectList);
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => UpdateAnchorVisibility();

    private void UpdateAnchorVisibility()
    {
        AnchorPanel.Visibility = DetailPanel.Visibility == Visibility.Visible && ActualWidth >= 900
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    // ── 反馈 ──────────────────────────────────────────────────────────

    private void ShowFeedback(string title, string message, bool success = true)
    {
        FeedbackBar.Severity = success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
        FeedbackBar.Title = title;
        FeedbackBar.Message = message;
        FeedbackBar.IsOpen = true;
    }

    // ── 列表页 ────────────────────────────────────────────────────────

    private void RefreshProjectList()
    {
        ProjectListHost.Children.Clear();
        var projects = _store.Projects;
        EmptyHost.Visibility = projects.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var project in projects)
        {
            ProjectListHost.Children.Add(BuildProjectRow(project));
        }
    }

    private FrameworkElement BuildProjectRow(Project project)
    {
        var card = new Border
        {
            Background = ThemeBrushes.Get("CardBackgroundFillColorDefault"),
            BorderBrush = ThemeBrushes.Get("CardStrokeColorDefault"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Margin = new Thickness(0, 0, 0, 8),
        };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var main = new Button
        {
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(16, 10, 16, 10),
        };
        var textStack = new StackPanel { Spacing = 2 };
        textStack.Children.Add(new TextBlock
        {
            Text = project.Name,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        });
        textStack.Children.Add(new TextBlock
        {
            Text = $"{project.Type.ToUpperInvariant()} | {project.Path}",
            Foreground = ThemeBrushes.Get("TextFillColorSecondaryBrush"),
            FontSize = 12,
        });
        main.Content = textStack;
        Grid.SetColumn(main, 0);
        main.Click += async (_, _) => await OpenProjectDetailAsync(project);
        grid.Children.Add(main);

        var menuButton = new Button
        {
            Content = "…",
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            Width = 36,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(menuButton, 1);
        menuButton.Click += async (_, _) => await ShowProjectMenuAsync(project, menuButton);
        grid.Children.Add(menuButton);

        card.Child = grid;
        return card;
    }

    private async Task ShowProjectMenuAsync(Project project, Button anchor)
    {
        AppSettings settings;
        try
        {
            settings = await AppSettings.LoadAsync(DataDir);
        }
        catch
        {
            settings = new AppSettings();
        }

        string SilentLabel() => project.SilentLaunchOverride is null
            ? $"静默启动（全局{(settings.SilentLaunch ? "开" : "关")}）"
            : project.SilentLaunchOverride.Value ? "静默启动（本项目开）" : "静默启动（本项目关）";
        string RevealerLabel() => project.AutoRevealerOverride is null
            ? $"伴随 Revealer（全局{(settings.AutoRevealer ? "开" : "关")}）"
            : project.AutoRevealerOverride.Value ? "伴随 Revealer（本项目开）" : "伴随 Revealer（本项目关）";

        var flyout = new MenuFlyout();
        flyout.Items.Add(MenuItem("删除", () => _ = DeleteProjectAsync(project)));
        flyout.Items.Add(MenuItem("重设为默认值", () => _ = ResetProjectAsync(project)));
        flyout.Items.Add(MenuItem(project.IsGlobalRelative ? "切换为绝对路径" : "切换为相对路径",
            () => _ = ToggleRelativeAsync(project)));
        flyout.Items.Add(MenuItem("重跑 Setup（覆盖）", () => _ = RunSetupAsync(project)));
        flyout.Items.Add(MenuItem(SilentLabel(), () => _ = ToggleSilentAsync(project)));
        flyout.Items.Add(MenuItem(RevealerLabel(), () => _ = ToggleAutoRevealerAsync(project)));
        flyout.ShowAt(anchor);
    }

    private static MenuFlyoutItem MenuItem(string text, Action onClick)
    {
        var item = new MenuFlyoutItem { Text = text };
        item.Click += (_, _) => onClick();
        return item;
    }

    private async Task DeleteProjectAsync(Project project)
    {
        var check = new CheckBox { Content = "BTW Delete binded segatools.ini" };
        var content = new StackPanel { Spacing = 16 };
        content.Children.Add(new TextBlock { Text = $"Sure about deleting \"{project.Name}\" " });
        content.Children.Add(check);
        var dialog = MakeDialog("Confirm Deleting?", content,
            primary: "Confirm Deleting", close: "Cancel");
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        try
        {
            if (check.IsChecked == true)
            {
                var iniPath = Path.Combine(project.Path, "segatools.ini");
                if (File.Exists(iniPath)) File.Delete(iniPath);
            }
            await _store.RemoveByIdAsync(DataDir, project.Id);
        }
        catch (Exception ex)
        {
            ShowFeedback("Failed", ex.Message, success: false);
        }
    }

    private async Task ResetProjectAsync(Project project)
    {
        var dialog = MakeDialog("Reset to Default",
            new TextBlock { Text = "This will OVERWRITE segatools.ini with the default template. Continue?" },
            primary: "Overwrite", close: "Cancel");
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        try
        {
            var template = await SegatoolsUpdater.GetTemplateIniAsync(DataDir, project.Type);
            if (template is null)
                throw new Exception($"Template not found in segatools.zip for {project.Type}");
            Directory.CreateDirectory(project.Path);
            await File.WriteAllTextAsync(Path.Combine(project.Path, "segatools.ini"), template);
            ShowFeedback("Reset", "segatools.ini has been reset to default template.");
            if (_selected?.Id == project.Id && DetailPanel.Visibility == Visibility.Visible)
                await BuildFieldsAsync();
        }
        catch (Exception ex)
        {
            ShowFeedback("Failed", ex.Message, success: false);
        }
    }

    private async Task RunSetupAsync(Project project)
    {
        var dialog = MakeDialog("重跑 Setup（覆盖）",
            new TextBlock { Text = "将全量覆盖目标目录中的文件，包括 segatools.ini 与 dll/inject 文件。Continue?" },
            primary: "Overwrite", close: "Cancel");
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        try
        {
            await ExtractVarietyAsync(project.Type, project.Path, setup: true);
            ShowFeedback("Setup", "segatools has been overwritten.");
            if (_selected?.Id == project.Id && DetailPanel.Visibility == Visibility.Visible)
                await BuildFieldsAsync();
        }
        catch (Exception ex)
        {
            ShowFeedback("Failed", ex.Message, success: false);
        }
    }

    private async Task ToggleRelativeAsync(Project project)
    {
        try
        {
            var toRelative = !project.IsGlobalRelative;
            var iniPath = Path.Combine(project.Path, "segatools.ini");
            if (File.Exists(iniPath))
            {
                var ini = await IniReader.LoadAsync(project.Path);
                if (ini is not null)
                {
                    var converted = new Dictionary<string, IReadOnlyDictionary<string, string>>();
                    foreach (var section in ini.Sections)
                    {
                        var values = new Dictionary<string, string>();
                        foreach (var (key, value) in section.Values)
                        {
                            values[key] = ConvertPath(value, project.Path, toRelative);
                        }
                        converted[section.Name] = values;
                    }
                    await IniWriter.SaveAsync(project.Path, converted);
                }
            }
            project.IsGlobalRelative = toRelative;
            await _store.SaveAsync(DataDir);
            RefreshProjectList();
        }
        catch (Exception ex)
        {
            ShowFeedback("Failed", ex.Message, success: false);
        }
    }

    /// <summary>将路径在绝对/相对之间转换。非路径值原样返回（与 Flutter _convertPath 一致）。</summary>
    private static string ConvertPath(string value, string projectPath, bool toRelative)
    {
        if (toRelative)
        {
            if (Path.IsPathFullyQualified(value) || Path.IsPathRooted(value))
            {
                try { return Path.GetRelativePath(projectPath, value); }
                catch { return value; }
            }
        }
        else
        {
            if (!Path.IsPathFullyQualified(value) && !Path.IsPathRooted(value) &&
                (value.Contains('\\') || value.Contains('/')))
            {
                try
                {
                    var abs = Path.GetFullPath(Path.Combine(projectPath, value));
                    if (abs != value) return abs;
                }
                catch { /* 不可解析时原样返回 */ }
            }
        }
        return value;
    }

    private async Task ToggleSilentAsync(Project project)
    {
        try
        {
            var settings = await AppSettings.LoadAsync(DataDir);
            var eff = project.EffectiveSilentLaunch(settings.SilentLaunch);
            project.SilentLaunchOverride = !eff;
            await _store.SaveAsync(DataDir);
            RefreshProjectList();
        }
        catch (Exception ex) { ShowFeedback("Failed", ex.Message, success: false); }
    }

    private async Task ToggleAutoRevealerAsync(Project project)
    {
        try
        {
            var settings = await AppSettings.LoadAsync(DataDir);
            var eff = project.EffectiveAutoRevealer(settings.AutoRevealer);
            project.AutoRevealerOverride = !eff;
            await _store.SaveAsync(DataDir);
            RefreshProjectList();
        }
        catch (Exception ex) { ShowFeedback("Failed", ex.Message, success: false); }
    }

    // ── 详情页 / 测试页 ───────────────────────────────────────────────

    private async Task OpenProjectDetailAsync(Project project)
    {
        _selected = project;
        _testVariety = null;
        _exportPath = null;
        _detailIsTest = false;
        _detailPath = project.Path;
        _gameTypeId = project.Type;
        _isGlobalRelative = project.IsGlobalRelative;
        DetailTitleText.Text = project.Name;
        BottomPathButton.Content = project.Path;
        BottomRightText.Text = $"Created at : {project.CreatedAt}";
        ListPanel.Visibility = Visibility.Collapsed;
        DetailPanel.Visibility = Visibility.Visible;
        SearchTextBox.Text = "";
        _searchKeyword = "";
        await BuildFieldsAsync();
        UpdateAnchorVisibility();
    }

    private async Task OpenTestVarietyAsync(string type)
    {
        var testRoot = Path.Combine(DataDir, "test");
        var workDir = Path.Combine(testRoot, type);
        var workIni = Path.Combine(workDir, "segatools.ini");
        var exportPath = Path.Combine(testRoot, $"{type}_TEST.ini");
        Directory.CreateDirectory(workDir);
        if (File.Exists(exportPath))
        {
            File.Copy(exportPath, workIni, overwrite: true);
        }
        else if (!File.Exists(workIni))
        {
            var template = await SegatoolsUpdater.GetTemplateIniAsync(DataDir, type);
            await File.WriteAllTextAsync(workIni, template ?? "[vfs]\namfs=\noption=\nappdata=\n");
        }

        var label = GameTypes.FindById(type)?.Label ?? type;
        _selected = null;
        _testVariety = type;
        _exportPath = exportPath;
        _detailIsTest = true;
        _detailPath = workDir;
        _gameTypeId = type;
        _isGlobalRelative = false;
        DetailTitleText.Text = $"TEST · {label}";
        BottomPathButton.Content = exportPath;
        BottomRightText.Text = $"Save exports to {type.ToUpperInvariant()}_TEST.ini";
        ListPanel.Visibility = Visibility.Collapsed;
        DetailPanel.Visibility = Visibility.Visible;
        SearchTextBox.Text = "";
        _searchKeyword = "";
        await BuildFieldsAsync();
        UpdateAnchorVisibility();
    }

    private async Task BuildFieldsAsync()
    {
        _building = true;
        try
        {
            FieldsHost.Children.Clear();
            AnchorHost.Children.Clear();
            _states.Clear();
            _rowsBySection.Clear();
            _cardBySection.Clear();
            _anchorDots.Clear();
            _rsDownloadButton = null;
            _rsProgressRing = null;
            _rsProgressText = null;
            _rsVersionText = null;
            _rsDeviceCombo = null;
            _deviceFiles.Clear();

            var hasChuniioPanel = false;
            var ini = await IniReader.LoadAsync(_detailPath);
            var ctx = new FieldRowContext
            {
                ProjectPath = _detailPath,
                IsGlobalRelative = _isGlobalRelative,
            };

            foreach (var section in ResolveSectionNames(_gameTypeId))
            {
                var fields = new List<CatalogField>(ConfigSectionCatalog.GetFields(section, _gameTypeId));

                // keyboard：额外发现 ini 中存在但不在预设内的键（Flutter KeyboardSection._load）
                var secIniForExtra = ini?.Section(section);
                if (section == "keyboard" && secIniForExtra is not null)
                {
                    var known = new HashSet<string>(fields.Select(f => f.Def.Key), StringComparer.OrdinalIgnoreCase);
                    foreach (var key in secIniForExtra.Values.Keys)
                    {
                        if (known.Contains(key)) continue;
                        fields.Add(key == "speed_modifier"
                            ? new CatalogField { Def = new FieldDef(section, key, key, FieldKind.Text) }
                            : new CatalogField { Def = new FieldDef(section, key, key, FieldKind.Vk) });
                    }
                }
                if (fields.Count == 0) continue;

                var secIni = ini?.Section(section);
                var states = new Dictionary<string, FieldState>(StringComparer.OrdinalIgnoreCase);
                var entries = new List<RowEntry>();
                var rowsStack = new StackPanel { Spacing = 4 };

                foreach (var field in fields)
                {
                    var state = new FieldState(ResolveInitialValue(field, secIni));
                    states[field.Def.Key] = state;
                    var secCopy = section;
                    state.Changed += _ => OnFieldChanged(secCopy);
                    var row = FieldRowFactory.CreateRow(field, state, ctx);
                    entries.Add(new RowEntry(field, state, row));
                    rowsStack.Children.Add(row);
                }

                if (section == "chuniio")
                {
                    AppendChuniioPanel(rowsStack);
                    hasChuniioPanel = true;
                }

                _states[section] = states;
                _rowsBySection[section] = entries;

                var card = BuildSectionCard(section, rowsStack);
                _cardBySection[section] = card;
                FieldsHost.Children.Add(card);

                // 锚点导航项（≥900px 时左侧栏可见，见 UpdateAnchorVisibility）
                var dot = new Microsoft.UI.Xaml.Shapes.Ellipse
                {
                    Width = 8, Height = 8, Fill = new SolidColorBrush(Microsoft.UI.Colors.Orange),
                    VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed,
                };
                _anchorDots[section] = dot;
                var anchorContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                anchorContent.Children.Add(dot);
                anchorContent.Children.Add(new TextBlock { Text = $"[{section}]", TextTrimming = TextTrimming.CharacterEllipsis });
                var anchorButton = new Button
                {
                    Content = anchorContent,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(8, 4, 8, 4),
                };
                var cardCopy = card;
                anchorButton.Click += (_, _) =>
                {
                    try { cardCopy.StartBringIntoView(); } catch { /* 未布局时忽略 */ }
                };
                AnchorHost.Children.Add(anchorButton);
            }

            _baseline = Snapshot();
            if (hasChuniioPanel) await ScanChuniioRsAsync();
        }
        finally
        {
            _building = false;
        }
        RefreshVisibility();
        UpdateDirtyUi();
    }

    private Border BuildSectionCard(string section, UIElement content)
    {
        var stack = new StackPanel();
        var header = new TextBlock
        {
            Text = $"[{section}]",
            Margin = new Thickness(16, 12, 16, 0),
            FontSize = 16,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        };
        stack.Children.Add(header);
        stack.Children.Add(new Border
        {
            Height = 1,
            Margin = new Thickness(0, 8, 0, 0),
            Background = ThemeBrushes.Get("DividerStrokeColorDefault"),
        });
        var body = new StackPanel { Margin = new Thickness(16, 4, 16, 12), Spacing = 6 };
        body.Children.Add(content);
        stack.Children.Add(body);

        return new Border
        {
            Background = ThemeBrushes.Get("CardBackgroundFillColorDefault"),
            BorderBrush = ThemeBrushes.Get("CardStrokeColorDefault"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Child = stack,
        };
    }

    private string ResolveInitialValue(CatalogField field, IniSection? secIni)
    {
        var key = field.Def.Key;
        // 页面状态伪字段：由同 section 其它键推导（Flutter chuniio._dual / slider._keyboardBind 初始化）
        if (key == "__dual")
        {
            if (secIni is null) return "0";
            return (!string.IsNullOrEmpty(secIni.RawGet("path32")) ||
                    !string.IsNullOrEmpty(secIni.RawGet("path64"))) ? "1" : "0";
        }
        if (key == "__keyboardBind")
        {
            if (secIni is null) return "0";
            for (var i = 1; i <= 32; i++)
            {
                var v = secIni.RawGet($"cell{i}");
                if (!string.IsNullOrEmpty(v) && v != "0x00") return "1";
            }
            return "0";
        }
        if (secIni is not null)
        {
            var raw = secIni.RawGet(key);
            if (raw is not null) return raw;
        }
        // 无 ini 值时回落描述符默认（等价于 Flutter 各 _load 的 fallback / 初始状态值）
        if (field.Def.DefaultValue.Length > 0) return field.Def.DefaultValue;
        if (field.Def.Kind == FieldKind.Toggle) return field.Def.DefaultBool ? "1" : "0";
        return "";
    }

    private void OnFieldChanged(string section)
    {
        if (_building) return;
        RefreshVisibility();
        UpdateDirtyUi();
    }

    private Dictionary<string, string> SectionValues(string section)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (_states.TryGetValue(section, out var states))
        {
            foreach (var (key, state) in states) dict[key] = state.Value;
        }
        return dict;
    }

    private void RefreshVisibility()
    {
        foreach (var (section, entries) in _rowsBySection)
        {
            var values = SectionValues(section);
            var anyVisible = false;
            foreach (var entry in entries)
            {
                var visibleByRule = entry.Field.VisibleWhen?.Invoke(values) ?? true;
                var visibleBySearch = _searchKeyword.Length == 0 ||
                    entry.Field.Def.Label.Contains(_searchKeyword, StringComparison.OrdinalIgnoreCase) ||
                    entry.Field.Def.Key.Contains(_searchKeyword, StringComparison.OrdinalIgnoreCase);
                var visible = visibleByRule && visibleBySearch;
                entry.Row.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                SetEnabledDeep(entry.Row, entry.Field.EnabledWhen?.Invoke(values) ?? true);
                anyVisible |= visible;
            }
            if (_cardBySection.TryGetValue(section, out var card))
            {
                card.Visibility = _searchKeyword.Length == 0 || anyVisible
                    ? Visibility.Visible : Visibility.Collapsed;
            }
        }
    }

    /// <summary>IsEnabled 只在 Control 上：递归下发到行内所有控件子节点（容器本身是 StackPanel）。</summary>
    private static void SetEnabledDeep(DependencyObject element, bool enabled)
    {
        if (element is Control control) control.IsEnabled = enabled;
        var count = VisualTreeHelper.GetChildrenCount(element);
        for (var i = 0; i < count; i++)
        {
            SetEnabledDeep(VisualTreeHelper.GetChild(element, i), enabled);
        }
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        _searchKeyword = SearchTextBox.Text?.Trim() ?? "";
        RefreshVisibility();
    }

    private Dictionary<string, Dictionary<string, string>> Snapshot()
    {
        var snap = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (section, states) in _states)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, state) in states) dict[key] = state.Value;
            snap[section] = dict;
        }
        return snap;
    }

    private bool IsDirty => !ConfigEquals(Snapshot(), _baseline);

    private static bool ConfigEquals(
        Dictionary<string, Dictionary<string, string>> a,
        Dictionary<string, Dictionary<string, string>> b)
    {
        if (a.Count != b.Count) return false;
        foreach (var (section, values) in a)
        {
            if (!b.TryGetValue(section, out var other) || other.Count != values.Count) return false;
            foreach (var (key, value) in values)
            {
                if (!other.TryGetValue(key, out var ov) || ov != value) return false;
            }
        }
        return true;
    }

    private bool SectionIsDirty(string section)
    {
        var current = SectionValues(section);
        if (!_baseline.TryGetValue(section, out var baseValues)) return current.Count > 0;
        if (current.Count != baseValues.Count) return true;
        foreach (var (key, value) in current)
        {
            if (!baseValues.TryGetValue(key, out var bv) || bv != value) return true;
        }
        return false;
    }

    private void UpdateDirtyUi()
    {
        var dirty = IsDirty;
        DirtyDot.Visibility = dirty ? Visibility.Visible : Visibility.Collapsed;
        DirtyText.Visibility = dirty ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (section, dot) in _anchorDots)
        {
            dot.Visibility = SectionIsDirty(section) ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private Dictionary<string, IReadOnlyDictionary<string, string>> BuildConfigDict()
    {
        var result = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (section, entries) in _rowsBySection)
        {
            var values = SectionValues(section);
            var secDict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries)
            {
                var key = entry.Field.Def.Key;
                if (key.StartsWith("__", StringComparison.Ordinal)) continue; // 伪字段不入 ini
                if (entry.Field.SaveWhen is not null && !entry.Field.SaveWhen(values)) continue;
                if (entry.Field.OmitWhenEmpty && string.IsNullOrEmpty(entry.State.Value)) continue;
                secDict[key] = entry.State.Value;
            }
            result[section] = secDict;
        }
        return result;
    }

    private async Task SaveCurrentAsync()
    {
        if (_isSaving) return;
        _isSaving = true;
        SaveRing.Visibility = Visibility.Visible;
        SaveButton.IsEnabled = false;
        try
        {
            var ok = await IniWriter.SaveAsync(_detailPath, BuildConfigDict());
            if (!ok)
            {
                ShowFeedback("Failed", "保存 segatools.ini 失败", success: false);
                return;
            }
            if (_detailIsTest && _exportPath is not null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_exportPath)!);
                File.Copy(Path.Combine(_detailPath, "segatools.ini"), _exportPath, overwrite: true);
            }
            _baseline = Snapshot();
            UpdateDirtyUi();
            ShowFeedback(_detailIsTest ? "Exported" : "Saved",
                _detailIsTest ? $"Saved to {_exportPath}" : "Synced");
        }
        catch (Exception ex)
        {
            ShowFeedback(_detailIsTest ? "Export failed" : "Failed", ex.Message, success: false);
        }
        finally
        {
            _isSaving = false;
            SaveRing.Visibility = Visibility.Collapsed;
            SaveButton.IsEnabled = true;
        }
    }

    private async void OnSaveClick(object sender, RoutedEventArgs e) => await SaveCurrentAsync();

    private async Task<bool> ConfirmDiscardIfDirtyAsync()
    {
        if (!IsDirty) return true;
        var dialog = MakeDialog("未保存的修改",
            new TextBlock { Text = "离开前如何处理未保存的修改？" },
            primary: "保存并离开", secondary: "放弃修改", close: "取消");
        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            await SaveCurrentAsync();
            return !IsDirty;
        }
        return result == ContentDialogResult.Secondary;
    }

    private async void OnBackClick(object sender, RoutedEventArgs e)
    {
        if (await ConfirmDiscardIfDirtyAsync())
        {
            CloseDetail();
        }
    }

    private void CloseDetail()
    {
        _selected = null;
        _testVariety = null;
        _detailIsTest = false;
        _baseline = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        _searchKeyword = "";
        DetailPanel.Visibility = Visibility.Collapsed;
        ListPanel.Visibility = Visibility.Visible;
        RefreshProjectList();
        UpdateAnchorVisibility();
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e)
    {
        if (IsDirty)
        {
            var dialog = MakeDialog("未保存的修改",
                new TextBlock { Text = "重新加载将放弃未保存的修改，确定继续？" },
                primary: "放弃并重新加载", close: "取消");
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        }
        await BuildFieldsAsync();
    }

    private void OnOpenFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_detailPath}\"")
            {
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            ShowFeedback("Unable to open the path", ex.Message, success: false);
        }
    }

    // ── chuniio-rs 下载区（chuniio_section.dart 对应） ─────────────────

    private void AppendChuniioPanel(StackPanel host)
    {
        var panel = new StackPanel { Spacing = 8, Margin = new Thickness(0, 12, 0, 0) };
        panel.Children.Add(new TextBlock
        {
            Text = "chuniio-rs",
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        });

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        _rsDownloadButton = new Button { Content = "下载最新" };
        _rsDownloadButton.Click += async (_, _) => await DownloadChuniioRsAsync();
        row.Children.Add(_rsDownloadButton);
        _rsProgressRing = new ProgressRing
        {
            Width = 14, Height = 14, IsActive = true, Visibility = Visibility.Collapsed,
        };
        row.Children.Add(_rsProgressRing);
        _rsProgressText = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed,
        };
        row.Children.Add(_rsProgressText);
        _rsVersionText = new TextBlock { Text = "未下载", VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(_rsVersionText);
        panel.Children.Add(row);

        _rsDeviceCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            PlaceholderText = "选择设备",
        };
        _rsDeviceCombo.SelectionChanged += (_, _) =>
        {
            if (_rsDeviceCombo.SelectedItem is ComboBoxItem ci && ci.Tag is string label)
                ApplyChuniioDevice(label);
        };
        panel.Children.Add(_rsDeviceCombo);
        host.Children.Add(panel);
    }

    private FieldState? GetState(string section, string key) =>
        _states.TryGetValue(section, out var states) && states.TryGetValue(key, out var state) ? state : null;

    private string ToStoredPath(string path) => _isGlobalRelative && _detailPath.Length > 0
        ? Path.GetRelativePath(_detailPath, path)
        : Path.GetFullPath(path);

    private bool ChuniioDownloadIsChusan =>
        GetState("chuniio", "__dual")?.Value == "1" ||
        File.Exists(Path.Combine(_detailPath, "chusanApp.exe"));

    private void ApplyChuniioDevice(string label)
    {
        if (!_deviceFiles.TryGetValue(label, out var files) || files.Count == 0) return;
        if (files.Count == 2)
        {
            var x86 = files.FirstOrDefault(f => f.EndsWith("_x86.dll", StringComparison.OrdinalIgnoreCase)) ?? files[0];
            var x64 = files.FirstOrDefault(f => f.EndsWith("_x64.dll", StringComparison.OrdinalIgnoreCase)) ?? files[1];
            GetState("chuniio", "__dual")?.SetValue("1");
            GetState("chuniio", "path32")?.SetValue(ToStoredPath(x86));
            GetState("chuniio", "path64")?.SetValue(ToStoredPath(x64));
        }
        else
        {
            GetState("chuniio", "__dual")?.SetValue("0");
            GetState("chuniio", "path")?.SetValue(ToStoredPath(files[0]));
        }
    }

    private async Task ScanChuniioRsAsync()
    {
        try
        {
            _rsVersion = await ChuniioRsUpdater.SavedVersionAsync(DataDir);
        }
        catch
        {
            _rsVersion = null;
        }
        var files = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (_rsVersion is not null)
        {
            var pairs = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            void AddSingle(string label, string path)
            {
                var key = label;
                if (files.ContainsKey(key) || pairs.ContainsKey(key))
                    key = $"{label}({Path.GetFileName(Path.GetDirectoryName(path))})";
                files[key] = [path];
            }
            foreach (var flavor in new[] { "chusan", "chuni" })
            {
                var flavorDir = Path.Combine(DataDir, "chuniio-rs", _rsVersion, flavor);
                List<string> dlls;
                try { dlls = ChuniioRsUpdater.ListDlls(flavorDir); }
                catch { dlls = []; }
                foreach (var path in dlls)
                {
                    var baseName = Path.GetFileNameWithoutExtension(path);
                    var lower = baseName.ToLowerInvariant();
                    string? arch = null;
                    var device = baseName;
                    if (lower.EndsWith("_x86")) { arch = "x86"; device = baseName[..^4]; }
                    else if (lower.EndsWith("_x64")) { arch = "x64"; device = baseName[..^4]; }
                    if (device.StartsWith("chuniio_", StringComparison.OrdinalIgnoreCase))
                        device = device["chuniio_".Length..];
                    if (arch is not null)
                    {
                        if (!pairs.TryGetValue(device, out var m))
                        {
                            m = new Dictionary<string, string>();
                            pairs[device] = m;
                        }
                        m[arch] = path;
                    }
                    else
                    {
                        AddSingle(device, path);
                    }
                }
            }
            foreach (var (device, m) in pairs)
            {
                var key = device;
                if (files.ContainsKey(key)) key = $"{key}(pair)";
                var list = new List<string>();
                if (m.TryGetValue("x86", out var x86)) list.Add(x86);
                if (m.TryGetValue("x64", out var x64)) list.Add(x64);
                files[key] = list;
            }
        }
        _deviceFiles.Clear();
        foreach (var (k, v) in files) _deviceFiles[k] = v;

        if (_rsDeviceCombo is not null)
        {
            _rsDeviceCombo.Items.Clear();
            foreach (var label in _deviceFiles.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
            {
                _rsDeviceCombo.Items.Add(new ComboBoxItem { Content = label, Tag = label });
            }
        }
        if (_rsVersionText is not null)
        {
            _rsVersionText.Text = _rsVersion is null
                ? "未下载"
                : _rsVersion.StartsWith('v') ? $"当前 {_rsVersion}" : $"当前 v{_rsVersion}";
        }
    }

    private async Task DownloadChuniioRsAsync()
    {
        if (_rsDownloading) return;
        _rsDownloading = true;
        if (_rsDownloadButton is not null) _rsDownloadButton.IsEnabled = false;
        if (_rsProgressRing is not null) _rsProgressRing.Visibility = Visibility.Visible;
        if (_rsProgressText is not null)
        {
            _rsProgressText.Visibility = Visibility.Visible;
            _rsProgressText.Text = "0%";
        }
        try
        {
            var isChusan = ChuniioDownloadIsChusan;
            var asset = await ChuniioRsUpdater.FetchLatestAsync(isChusan);
            if (asset is null)
                throw new Exception($"未找到 chuniio-rs {(isChusan ? "chusan" : "chuni")} 资产");
            var progress = new Progress<int>(pct =>
            {
                if (_rsProgressText is not null) _rsProgressText.Text = $"{pct}%";
            });
            await ChuniioRsUpdater.DownloadAndExtractAsync(asset, DataDir, isChusan, progress);
            await ScanChuniioRsAsync();
            ShowFeedback("chuniio-rs", $"下载完成 {_rsVersion ?? asset.Tag}");
        }
        catch (Exception ex)
        {
            ShowFeedback("下载失败", ex.Message, success: false);
        }
        finally
        {
            _rsDownloading = false;
            if (_rsDownloadButton is not null) _rsDownloadButton.IsEnabled = true;
            if (_rsProgressRing is not null) _rsProgressRing.Visibility = Visibility.Collapsed;
            if (_rsProgressText is not null) _rsProgressText.Visibility = Visibility.Collapsed;
        }
    }

    // ── section 解析 ──────────────────────────────────────────────────

    private static IReadOnlyList<string> ResolveSectionNames(string gameTypeId)
    {
        var gt = GameTypes.FindById(gameTypeId);
        if (gt is not null && gt.Sections.Count > 0)
            return gt.Sections.Select(s => s.Name).ToArray();
        // Core 注册表为空时的回落（与 registry.dart 的 sections 列表一致）
        return FallbackSections.GetValueOrDefault(gameTypeId.ToLowerInvariant(), [])
            .OrderBy(s => s, StringComparer.Ordinal).ToArray();
    }

    private static readonly Dictionary<string, string[]> FallbackSections = new()
    {
        ["chusan"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "system", "gfx", "led15093", "led", "aimeio", "chuniio", "io3", "ir", "slider"],
        ["mai2"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "system", "led15070", "unity", "aimeio", "mai2io", "io4", "button", "touch"],
        ["mu3"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "system", "gfx", "unity", "led15093", "led", "aimeio", "mu3io", "io4"],
        ["chuni"] = ["vfs", "aime", "dns", "netenv", "keychip", "pcbid", "gfx", "led15093", "led", "aimeio", "chuniio", "io3", "ir", "slider"],
        ["idac"] = ["vfs", "aime", "dns", "netenv", "keychip", "pcbid", "system", "ffb", "led15070", "indrun", "aimeio", "idacio", "io4", "xinput", "dinput"],
        ["idz"] = ["vfs", "aime", "dns", "netenv", "keychip", "pcbid", "ds", "gpio", "ffb", "led15070", "gfx", "aimeio", "idzio", "io3", "xinput", "dinput"],
        ["ekt"] = ["vfs", "aime", "dns", "netenv", "keychip", "system", "unity", "gfx", "printer", "flatPanelReader", "y3ws", "led15093", "aimeio", "ektio", "y3io", "io4", "keyboard"],
        ["sekito"] = ["vfs", "aime", "aime2", "dns", "netenv", "keychip", "pcbid", "gpio", "eeprom", "sram", "printer", "gfx", "flatPanelReader", "y3ws", "led15093", "aimeio", "sekitoio", "y3io", "io4", "keyboard"],
        ["diva"] = ["vfs", "aime", "dns", "netenv", "gpio", "keychip", "pcbid", "touch", "gfx", "printer", "aimeio", "divaio", "io3", "slider", "buttons", "keyboard", "xinput", "dinput"],
        ["apm3"] = ["vfs", "aime", "vfd", "led15093", "dns", "netenv", "keychip", "pcbid", "system", "touch", "unity", "mount", "video", "aimeio", "apm3io", "io4", "keyboard", "xinput", "dinput"],
        ["carol"] = ["vfs", "aime", "dns", "netenv", "gpio", "keychip", "pcbid", "gfx", "aimeio", "io3"],
        ["cm"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "system", "touch", "unity", "printer", "aimeio", "io4"],
        ["cxb"] = ["vfs", "aime", "led", "dns", "netenv", "keychip", "pcbid", "eeprom", "sram", "gfx", "aimeio", "cxbio", "revio"],
        ["fgo"] = ["vfs", "aime", "vfd", "deckReader", "ftdi", "led15093", "dns", "netenv", "keychip", "pcbid", "system", "gfx", "touch", "printer", "aimeio", "fgoio", "io4", "xinput", "keyboard"],
        ["kemono"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "gpio", "unity", "printer", "led15093", "aimeio", "kemonoio", "io3"],
        ["mercury"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "system", "gfx", "touch", "elizabeth", "aimeio", "mercuryio", "io4"],
        ["swdc"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "system", "ffb", "aimeio", "swdcio", "io4", "xinput", "dinput"],
        ["tokyo"] = ["vfs", "dns", "netenv", "keychip", "pcbid", "system", "led15093", "zinput", "aimeio", "tokyoio", "io4", "keyboard"],
        ["hodzero"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "system", "gun", "led15070", "aimeio", "hodzeroio", "io4", "xinput", "keyboard"],
    };

    // ── 测试对话框 ────────────────────────────────────────────────────

    private async void OnTestClick(object sender, RoutedEventArgs e)
    {
        var choices = VarietyChoices();
        if (choices.Count == 0)
        {
            ShowFeedback("Failed", "没有可用的游戏种类", success: false);
            return;
        }
        var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var (id, label, _) in choices)
        {
            combo.Items.Add(new ComboBoxItem { Content = label, Tag = id });
        }
        combo.SelectedIndex = 0;
        var exportText = new TextBlock
        {
            FontSize = 12,
            Foreground = ThemeBrushes.Get("AccentTextFillColorPrimaryBrush"),
            TextWrapping = TextWrapping.Wrap,
        };
        void UpdateExport()
        {
            var id = (combo.SelectedItem as ComboBoxItem)?.Tag as string ?? choices[0].Id;
            exportText.Text = Path.Combine(DataDir, "test", $"{id}_TEST.ini");
        }
        combo.SelectionChanged += (_, _) => UpdateExport();
        UpdateExport();

        var content = new StackPanel { Spacing = 8, Width = 400 };
        content.Children.Add(new TextBlock { Text = "VARIETY", FontSize = 12 });
        content.Children.Add(combo);
        content.Children.Add(new TextBlock { Text = "进入后将直接编辑测试配置，保存时导出到：", FontSize = 12 });
        content.Children.Add(exportText);

        var dialog = MakeDialog("Open Test Config", content, primary: "Open", close: "Cancel");
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            var id = (combo.SelectedItem as ComboBoxItem)?.Tag as string;
            if (id is not null)
            {
                try { await OpenTestVarietyAsync(id); }
                catch (Exception ex) { ShowFeedback("Failed to open test config", ex.Message, success: false); }
            }
        }
    }

    // ── 导入向导（import_dialog.dart） ────────────────────────────────

    private readonly record struct VarietyChoice(string Id, string Label, string DetectFile);

    private static List<VarietyChoice> VarietyChoices()
    {
        if (GameTypes.All.Count > 0)
        {
            return GameTypes.SortedByLabel
                .Select(gt => new VarietyChoice(gt.Id, gt.Label, gt.DetectFile)).ToList();
        }
        // Core 注册表为空时的回落（id/Label/检测文件，与 registry.dart 一致）
        return
        [
            new("apm3", "APM3", "apm3hook.dll"), new("carol", "Carol", "carolhook.dll"),
            new("chuni", "Chuni", "chunihook.dll"), new("chusan", "Chusan", "chusanApp.exe"),
            new("cm", "CM", "cmhook.dll"), new("cxb", "CXB", "cxbhook.dll"),
            new("diva", "Diva", "divahook.dll"), new("ekt", "EKT", "ekthook.dll"),
            new("fgo", "FGO", "fgohook.dll"), new("hodzero", "Hodzero", "hodzerohook.dll"),
            new("idac", "IDAC", "idachook.dll"), new("idz", "IDZ", "idzhook.dll"),
            new("kemono", "Kemono", "kemonohook.dll"), new("mai2", "Mai2", "mai2hook.dll"),
            new("mercury", "Mercury", "mercuryhook.dll"), new("mu3", "Mu3", "mu3hook.dll"),
            new("sekito", "Sekito", "sekitohook.dll"), new("swdc", "SWDC", "swdchook.dll"),
            new("tokyo", "Tokyo", "tokyohook.dll"),
        ];
    }

    private static List<string> DetectTypes(string dirPath, List<VarietyChoice> choices)
    {
        var results = new List<string>();
        try
        {
            if (!Directory.Exists(dirPath)) return results;
            var files = new HashSet<string>(
                Directory.EnumerateFileSystemEntries(dirPath).Select(p => Path.GetFileName(p)));
            foreach (var choice in choices)
            {
                if (files.Contains(choice.DetectFile)) results.Add(choice.Id);
            }
        }
        catch { /* 目录不可读返回空 */ }
        return results;
    }

    private ContentDialog MakeDialog(string title, UIElement content,
        string primary = "", string? secondary = null, string close = "")
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = content,
            XamlRoot = XamlRoot,
        };
        if (primary.Length > 0)
        {
            dialog.PrimaryButtonText = primary;
            dialog.DefaultButton = ContentDialogButton.Primary;
        }
        if (secondary is not null) dialog.SecondaryButtonText = secondary;
        if (close.Length > 0) dialog.CloseButtonText = close;
        return dialog;
    }

    private async Task<string?> PickFolderAsync()
    {
        try
        {
            var picker = new FolderPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, App.WindowHandle);
            picker.SuggestedStartLocation = PickerLocationId.ComputerFolder;
            picker.FileTypeFilter.Add("*");
            var folder = await picker.PickSingleFolderAsync();
            return folder?.Path;
        }
        catch
        {
            return null;
        }
    }

    private (StackPanel Panel, TextBox PathBox, ComboBox VarietyCombo, TextBox NameBox,
        CheckBox SetupCheck, TextBlock WarningText) BuildPathFields(
        List<VarietyChoice> choices, bool withName)
    {
        var panel = new StackPanel { Spacing = 12, Width = 420 };
        var warning = new TextBlock
        {
            Foreground = new SolidColorBrush(Microsoft.UI.Colors.Orange),
            FontSize = 12, Visibility = Visibility.Collapsed,
        };

        panel.Children.Add(new TextBlock { Text = "PATH", FontSize = 12 });
        var pathRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var pathBox = new TextBox { PlaceholderText = "选择游戏目录", Width = 340 };
        var pickButton = new Button { Content = "选择…" };
        pickButton.Click += async (_, _) =>
        {
            var picked = await PickFolderAsync();
            if (picked is not null) pathBox.Text = picked;
        };
        pathRow.Children.Add(pathBox);
        pathRow.Children.Add(pickButton);
        panel.Children.Add(pathRow);
        panel.Children.Add(warning);

        panel.Children.Add(new TextBlock { Text = "VARIETY", FontSize = 12 });
        var varietyCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var (id, label, _) in choices)
        {
            varietyCombo.Items.Add(new ComboBoxItem { Content = label, Tag = id });
        }
        if (varietyCombo.Items.Count > 0) varietyCombo.SelectedIndex = 0;
        panel.Children.Add(varietyCombo);

        TextBox nameBox = null!;
        if (withName)
        {
            panel.Children.Add(new TextBlock { Text = "NAME", FontSize = 12 });
            nameBox = new TextBox { PlaceholderText = "e.g. init" };
            panel.Children.Add(nameBox);
        }

        var setupCheck = new CheckBox
        {
            Content = "Setup 模式（全量覆盖，含 segatools.ini；取消则只补缺失文件）",
            IsChecked = true,
        };
        panel.Children.Add(setupCheck);
        return (panel, pathBox, varietyCombo, nameBox, setupCheck, warning);
    }

    private void SelectVariety(ComboBox combo, string id)
    {
        for (var i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is ComboBoxItem item && string.Equals(item.Tag as string, id, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedIndex = i;
                return;
            }
        }
    }

    private string SelectedVarietyId(ComboBox combo, string fallback) =>
        (combo.SelectedItem as ComboBoxItem)?.Tag as string ?? fallback;

    private async Task EnsureSegatoolsIniAsync(string targetPath, string type)
    {
        var iniPath = Path.Combine(targetPath, "segatools.ini");
        if (File.Exists(iniPath)) return;
        var template = await SegatoolsUpdater.GetTemplateIniAsync(DataDir, type);
        if (template is null) throw new Exception("Template not found in segatools.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(iniPath)!);
        await File.WriteAllTextAsync(iniPath, template);
    }

    private async void OnCreateClick(object sender, RoutedEventArgs e)
    {
        var settings = await AppSettings.LoadAsync(DataDir);
        var segatoolsValid = !string.IsNullOrEmpty(settings.SegatoolsVersion);
        var choices = VarietyChoices();
        var fields = BuildPathFields(choices, withName: true);
        var (panel, pathBox, varietyCombo, nameBox, setupCheck, warningText) = fields;

        var invalidPanel = new StackPanel { Spacing = 8, Visibility = segatoolsValid ? Visibility.Collapsed : Visibility.Visible };
        invalidPanel.Children.Add(new TextBlock
        {
            Text = "segatools.zip 已损坏",
            Foreground = new SolidColorBrush(Microsoft.UI.Colors.Orange),
            FontSize = 12,
        });
        var downloadButton = new Button { Content = "下载 segatools" };
        invalidPanel.Children.Add(downloadButton);
        panel.Children.Add(invalidPanel);

        var dialog = MakeDialog("Create Config", new ScrollViewer { Content = panel },
            primary: "创建", close: "取消");
        dialog.IsPrimaryButtonEnabled = false;

        void RefreshCanCreate()
        {
            dialog.IsPrimaryButtonEnabled =
                segatoolsValid && !string.IsNullOrWhiteSpace(nameBox.Text) && !string.IsNullOrWhiteSpace(pathBox.Text);
        }
        void ApplyDetection()
        {
            var path = pathBox.Text?.Trim() ?? "";
            if (path.Length == 0)
            {
                warningText.Visibility = Visibility.Collapsed;
                return;
            }
            var types = DetectTypes(path, choices);
            if (types.Count == 1)
            {
                SelectVariety(varietyCombo, types[0]);
                warningText.Visibility = Visibility.Collapsed;
            }
            else
            {
                warningText.Text = types.Count > 1 ? "可能存在数据冗余" : "无法读取游戏类型";
                warningText.Visibility = Visibility.Visible;
            }
        }
        pathBox.TextChanged += (_, _) => { ApplyDetection(); RefreshCanCreate(); };
        nameBox.TextChanged += (_, _) => RefreshCanCreate();
        downloadButton.Click += async (_, _) =>
        {
            downloadButton.IsEnabled = false;
            try
            {
                var progress = new Progress<int>(pct => downloadButton.Content = $"下载 segatools {pct}%");
                await SegatoolsUpdater.OnlineUpdateAsync(DataDir, progress);
                segatoolsValid = true;
                invalidPanel.Visibility = Visibility.Collapsed;
                RefreshCanCreate();
            }
            catch (Exception ex)
            {
                warningText.Text = $"下载失败：{ex.Message}";
                warningText.Visibility = Visibility.Visible;
            }
            finally
            {
                downloadButton.IsEnabled = true;
                downloadButton.Content = segatoolsValid ? "下载 segatools" : "下载 segatools";
            }
        };

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            var nameText = nameBox.Text.Trim();
            var targetPath = pathBox.Text.Trim();
            var type = SelectedVarietyId(varietyCombo, choices[0].Id);
            var setup = setupCheck.IsChecked == true;
            try
            {
                await ExtractVarietyAsync(type, targetPath, setup: setup);
                await EnsureSegatoolsIniAsync(targetPath, type);
            }
            catch (Exception ex)
            {
                warningText.Text = $"Create failed: {ex.Message}";
                warningText.Visibility = Visibility.Visible;
                return;
            }
            var project = new Project
            {
                Id = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(),
                Name = nameText,
                Path = targetPath,
                Type = type,
                CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                SortIndex = _store.Projects.Count,
                ErrState = 0,
            };
            try
            {
                await _store.AddAsync(DataDir, project);
            }
            catch (Exception ex)
            {
                warningText.Text = $"Create failed: {ex.Message}";
                warningText.Visibility = Visibility.Visible;
                return;
            }
            dialog.Hide();
            ShowFeedback("Import successful", "segatools has been installed.");
        };

        await dialog.ShowAsync();
    }

    private async void OnLoadSegatoolsClick(object sender, RoutedEventArgs e)
    {
        var settings = await AppSettings.LoadAsync(DataDir);
        var segatoolsValid = !string.IsNullOrEmpty(settings.SegatoolsVersion);
        var choices = VarietyChoices();
        var fields = BuildPathFields(choices, withName: false);
        var (panel, pathBox, varietyCombo, _, setupCheck, _) = fields;

        var addProjectCheck = new CheckBox
        {
            Content = "同时添加为项目",
            IsChecked = true,
        };
        panel.Children.Add(addProjectCheck);
        if (!segatoolsValid)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "segatools.zip 已损坏",
                Foreground = new SolidColorBrush(Microsoft.UI.Colors.Orange),
                FontSize = 12,
            });
        }

        var dialog = MakeDialog("Import segatools", new ScrollViewer { Content = panel },
            primary: "Import", close: "Cancel");
        dialog.IsPrimaryButtonEnabled = false;
        void RefreshCanImport() =>
            dialog.IsPrimaryButtonEnabled = segatoolsValid && !string.IsNullOrWhiteSpace(pathBox.Text);
        pathBox.TextChanged += (_, _) => RefreshCanImport();

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            var type = SelectedVarietyId(varietyCombo, choices[0].Id);
            var targetPath = pathBox.Text.Trim();
            var setup = setupCheck.IsChecked == true;
            var addProject = addProjectCheck.IsChecked == true;
            try
            {
                await ExtractVarietyAsync(type, targetPath, setup: setup);
            }
            catch (Exception ex)
            {
                ShowFeedback("Import failed", ex.Message, success: false);
                return;
            }
            dialog.Hide();
            ShowFeedback("Import successful", "segatools has been installed.");
            if (addProject)
            {
                ShowAddProjectDialog(type, targetPath);
            }
        };

        await dialog.ShowAsync();
    }

    /// <summary>「加载 segatools」勾选添加项目后的第二步（对应 Flutter ProjectDialogs.showCreateDialog 的简化版：
    /// 种类/路径预填且可选改，缺 ini 时写模板）。</summary>
    private async void ShowAddProjectDialog(string initialVariety, string initialPath)
    {
        var choices = VarietyChoices();
        var panel = new StackPanel { Spacing = 12, Width = 420 };
        panel.Children.Add(new TextBlock { Text = "VARIETY", FontSize = 12 });
        var varietyCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var (id, label, _) in choices)
        {
            varietyCombo.Items.Add(new ComboBoxItem { Content = label, Tag = id });
        }
        SelectVariety(varietyCombo, initialVariety);
        panel.Children.Add(varietyCombo);
        panel.Children.Add(new TextBlock { Text = "NAME", FontSize = 12 });
        var nameBox = new TextBox { PlaceholderText = "e.g init" };
        panel.Children.Add(nameBox);
        panel.Children.Add(new TextBlock { Text = "PATH", FontSize = 12 });
        var pathBox = new TextBox { PlaceholderText = "where segatools.ini exists", Text = initialPath };
        panel.Children.Add(pathBox);
        var warning = new TextBlock
        {
            Foreground = new SolidColorBrush(Microsoft.UI.Colors.Orange),
            FontSize = 12, Visibility = Visibility.Collapsed,
        };
        panel.Children.Add(warning);

        var dialog = MakeDialog("Create New Config", new ScrollViewer { Content = panel },
            primary: "Create & Save", close: "Cancel");
        dialog.IsPrimaryButtonEnabled = false;
        void Refresh() =>
            dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(nameBox.Text) &&
                                              !string.IsNullOrWhiteSpace(pathBox.Text);
        nameBox.TextChanged += (_, _) => Refresh();
        pathBox.TextChanged += (_, _) => Refresh();

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            var type = SelectedVarietyId(varietyCombo, initialVariety);
            var targetPath = pathBox.Text.Trim();
            try
            {
                await EnsureSegatoolsIniAsync(targetPath, type);
            }
            catch (Exception ex)
            {
                warning.Text = ex.Message;
                warning.Visibility = Visibility.Visible;
                return;
            }
            var project = new Project
            {
                Id = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(),
                Name = nameBox.Text.Trim(),
                Path = targetPath,
                Type = type,
                CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                SortIndex = _store.Projects.Count,
                ErrState = 0,
            };
            await _store.AddAsync(DataDir, project);
            dialog.Hide();
        };

        await dialog.ShowAsync();
    }

    /// <summary>从 {dataDir}/segatools.zip 解压指定 variety 到目标目录（平移 import_dialog.extractVariety）。</summary>
    private async Task ExtractVarietyAsync(string variety, string targetPath, bool setup = true)
    {
        var zipPath = Path.Combine(DataDir, "segatools.zip");
        using var outer = ZipFile.OpenRead(zipPath);
        var innerEntry = outer.Entries.FirstOrDefault(e => e.FullName == $"{variety}.zip" && e.Name.Length > 0)
            ?? throw new Exception($"Invalid zip: {variety}.zip missing in segatools.zip");
        byte[] innerBytes;
        using (var entryStream = innerEntry.Open())
        using (var ms = new MemoryStream())
        {
            await entryStream.CopyToAsync(ms);
            innerBytes = ms.ToArray();
        }

        Directory.CreateDirectory(targetPath);
        var destRoot = Path.GetFullPath(targetPath);
        using var ms2 = new MemoryStream(innerBytes);
        using var inner = new ZipArchive(ms2, ZipArchiveMode.Read);
        foreach (var entry in inner.Entries)
        {
            if (entry.Name.Length == 0) continue;
            var outFile = Path.GetFullPath(Path.Combine(
                destRoot, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            if (!outFile.StartsWith(destRoot, StringComparison.OrdinalIgnoreCase)) continue; // 防 zip-slip
            if (!setup && File.Exists(outFile)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(outFile)!);
            await using var entryStream = entry.Open();
            await using var outStream = new FileStream(
                outFile, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await entryStream.CopyToAsync(outStream);
        }
    }
}
