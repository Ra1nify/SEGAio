using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SEGAio.Services;
using SEGAio.ViewModels;
using Windows.UI;

namespace SEGAio.Pages;

/// <summary>
/// Revealer 页（全量版，平移自 lib/revealer/init.dart + option.dart）：
/// OptionBar（种类下拉 chusan/chuni/mu3/mai2 → 家族映射、口味下拉按种类目录、
/// 采样频率、点标题循环的调试等级 0/1/2、开始预览开关），内容区按家族切
/// Chusan（本页内嵌版式）/Mu3/Mai2 三个 Canvas 页，调试等级≥1 显示 ttyd 文本页。
/// </summary>
public sealed partial class RevealerPage : Page
{
    // 与 Flutter 版一致的亮态色常量
    private static readonly SolidColorBrush AirActiveBrush = new(ColorHelper.FromArgb(255, 0x18, 0xFF, 0xFF));
    private static readonly SolidColorBrush SliderActiveBrush = new(ColorHelper.FromArgb(255, 0xFF, 0xD7, 0x40));

    private static readonly (string Id, string Label)[] Varieties =
    [
        ("chusan", "Chusan"), ("chuni", "Chuni"), ("mu3", "Mu3"), ("mai2", "Mai2"),
    ];

    // 种类 → 口味目录（与 Flutter option.dart 的 _catalogue 一致）
    private static readonly Dictionary<string, string[]> Catalogue = new()
    {
        ["chusan"] = ["Rustnithm", "LaveritaV3", "TasollerV1", "TasollerV2", "TasollerPlus", "Yubideck"],
        ["chuni"] = ["LaveritaV2", "LaveritaV3", "TasollerV1", "TasollerV2", "TasollerPlus"],
        ["mu3"] = ["Yuangeki", "Ontroller"],
        ["mai2"] = ["ADX", "NDX", "Maitroller"],
    };

    private static readonly Color[] DebugColors =
    [
        ColorHelper.FromArgb(255, 0xAD, 0xD8, 0xE6), // Transferred
        ColorHelper.FromArgb(255, 0xE6, 0xBB, 0xAD), // Read Only
        ColorHelper.FromArgb(255, 0xFF, 0xD5, 0x00), // Read & Write
    ];

    private static readonly string[] DebugHints = ["Transferred", "Read Only", "Read & Write"];

    private int _debugLevel;
    private bool _built;
    private bool _subscribed;
    private bool _syncingToggle;

    // Chusan 版式状态
    private readonly Border?[] _airBorders = new Border?[6];     // 索引 = AIR 逻辑号-1
    private readonly Border?[] _sliderBorders = new Border?[32]; // 索引 = 逻辑号-1
    private Border? _sideService;
    private Border? _sideTest;
    private Border? _sysTest;
    private Border? _sysService;
    private FrameworkElement? _chusanView;
    private FrameworkElement? _ttydView;
    private TextBlock? _ttydText;
    private TextBlock? _ttydCount;
    private ScrollViewer? _ttydScroll;

    private readonly Mu3Page _mu3Page = new();
    private readonly Mai2Page _mai2Page = new();

    public RevealerViewModel ViewModel => RevealerViewModel.Shared;

    public RevealerPage()
    {
        InitializeComponent();
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.AttachDispatcher(DispatcherQueue.GetForCurrentThread());
        if (!_subscribed)
        {
            ViewModel.DataUpdated += OnDataUpdated;
            _subscribed = true;
        }
        if (!_built)
        {
            _built = true;
            BuildChusanView();
            BuildTtydView();
            FillMinors(CurrentVariety());
        }
        _debugLevel = ViewModel.CurrentDebugLevel;
        UpdateDebugAppearance();
        _syncingToggle = true;
        PreviewToggle.IsOn = ViewModel.IsRunning;
        _syncingToggle = false;
        SetControlsLocked(ViewModel.IsRunning);
        UpdateContent();
        RedrawChusan();
        UpdateTtydText();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_subscribed)
        {
            ViewModel.DataUpdated -= OnDataUpdated;
            _subscribed = false;
        }
    }

    // ── OptionBar ─────────────────────────────────────────────────────

    private string CurrentVariety()
    {
        if (VarietyCombo.SelectedItem is ComboBoxItem item && item.Tag is string id) return id;
        return "chusan";
    }

    private string CurrentMinor()
    {
        if (MinorCombo.SelectedItem is ComboBoxItem item && item.Tag is string id) return id;
        return MinorCombo.Items.Count > 0 && MinorCombo.Items[0] is ComboBoxItem first
            ? (string)first.Tag
            : "Rustnithm";
    }

    private void FillMinors(string variety)
    {
        MinorCombo.Items.Clear();
        var list = Catalogue.GetValueOrDefault(variety, Catalogue["chusan"]);
        foreach (var minor in list)
        {
            MinorCombo.Items.Add(new ComboBoxItem { Content = minor, Tag = minor });
        }
        if (MinorCombo.Items.Count > 0) MinorCombo.SelectedIndex = 0;
    }

    private int ValidateFreq()
    {
        if (!int.TryParse(FreqTextBox.Text?.Trim(), out var hz) || hz < 1 || hz > 100)
        {
            FreqTextBox.Text = "10";
            return 10;
        }
        return hz;
    }

    private void OnFreqLostFocus(object sender, RoutedEventArgs e) => ValidateFreq();

    private void OnVarietySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_built) return;
        FillMinors(CurrentVariety());
        UpdateContent();
    }

    private void OnDebugCycleClick(object sender, RoutedEventArgs e)
    {
        if (PreviewToggle.IsOn) return; // 运行中锁定（按钮亦禁用）
        _debugLevel = (_debugLevel + 1) % 3;
        UpdateDebugAppearance();
        UpdateContent();
    }

    private void UpdateDebugAppearance()
    {
        var locked = PreviewToggle.IsOn;
        var color = DebugColors[_debugLevel];
        if (locked)
        {
            color = ColorHelper.FromArgb(0x80, color.R, color.G, color.B);
        }
        DebugButton.Foreground = new SolidColorBrush(color);
        ToolTipService.SetToolTip(DebugButton,
            locked ? "Unlock to change debug mode" : DebugHints[_debugLevel]);
    }

    private void SetControlsLocked(bool locked)
    {
        VarietyCombo.IsEnabled = !locked;
        MinorCombo.IsEnabled = !locked;
        FreqTextBox.IsEnabled = !locked;
        DebugButton.IsEnabled = !locked;
    }

    private void OnPreviewToggled(object sender, RoutedEventArgs e)
    {
        if (_syncingToggle) return;
        if (PreviewToggle.IsOn)
        {
            var hz = ValidateFreq();
            var pollMs = (int)Math.Round(1000.0 / Math.Max(1, hz));
            ViewModel.Start(CurrentVariety(), CurrentMinor(), pollMs, _debugLevel);
        }
        else
        {
            ViewModel.Stop();
        }
        SetControlsLocked(PreviewToggle.IsOn);
        UpdateDebugAppearance();
    }

    // ── 内容切换 ──────────────────────────────────────────────────────

    private void UpdateContent()
    {
        if (_debugLevel >= 1)
        {
            ContentHost.Content = _ttydView;
            UpdateTtydText();
            return;
        }
        var family = RevealerViewModel.FamilyOf(CurrentVariety());
        ContentHost.Content = family switch
        {
            "Mu3" => _mu3Page,
            "Mai2" => _mai2Page,
            _ => _chusanView,
        };
    }

    private void OnDataUpdated()
    {
        // VM 已在 UI 线程触发（内部 DispatcherQueue 封送）
        RedrawChusan();
        _mu3Page.Redraw();
        _mai2Page.Redraw();
        if (_debugLevel >= 1) UpdateTtydText();
    }

    // ── Chusan 版式（平移 chusan.dart：上区服务列/AIR/SYSTEM 面板 + 下区滑条 2×16） ──

    private Border MakeCell(string label, Brush? background = null)
    {
        return new Border
        {
            BorderBrush = ThemeBrushes.Get("CardStrokeColorDefault"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Background = background ?? ThemeBrushes.Get("SubtleFillColorSecondaryBrush"),
            Margin = new Thickness(1.5),
            Child = new TextBlock
            {
                Text = label,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12,
                Foreground = ThemeBrushes.Get("TextFillColorSecondaryBrush"),
            },
        };
    }

    private static TextBlock CellText(Border cell) => (TextBlock)cell.Child;

    private void SetCellActive(Border? cell, bool active, Brush activeBrush)
    {
        if (cell is null) return;
        cell.Background = active ? activeBrush : ThemeBrushes.Get("SubtleFillColorSecondaryBrush");
        CellText(cell).Foreground = active
            ? new SolidColorBrush(ColorHelper.FromArgb(255, 0, 0, 0))
            : ThemeBrushes.Get("TextFillColorSecondaryBrush");
    }

    private void BuildChusanView()
    {
        var root = new Grid { Margin = new Thickness(16), RowSpacing = 12 };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(4, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6, GridUnitType.Star) });

        // 上区：[服务列70] [AIR 六格] [SYSTEM 面板100]
        var top = new Grid { ColumnSpacing = 12 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // 占位列
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });

        var side = new Grid();
        for (var i = 0; i < 4; i++) side.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        // COIN/SERV/TEST/CODE：协议仅 SERV/TEST 有数据（flag bit1/bit0），COIN/CODE 恒未亮
        var coin = MakeCell("COIN"); Grid.SetRow(coin, 0); side.Children.Add(coin);
        _sideService = MakeCell("SERV"); Grid.SetRow(_sideService, 1); side.Children.Add(_sideService);
        _sideTest = MakeCell("TEST"); Grid.SetRow(_sideTest, 2); side.Children.Add(_sideTest);
        var code = MakeCell("CODE"); Grid.SetRow(code, 3); side.Children.Add(code);
        Grid.SetColumn(side, 0);
        top.Children.Add(side);

        var airGrid = new Grid();
        for (var i = 0; i < 6; i++) airGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        for (var row = 0; row < 6; row++)
        {
            var logic = 6 - row; // 自上而下 6 → 1
            var cell = MakeCell($"AIR {logic}");
            Grid.SetRow(cell, row);
            airGrid.Children.Add(cell);
            _airBorders[logic - 1] = cell;
        }
        Grid.SetColumn(airGrid, 2);
        top.Children.Add(airGrid);

        var sysPanel = new Border
        {
            Background = ThemeBrushes.Get("CardBackgroundFillColorDefault"),
            BorderBrush = ThemeBrushes.Get("CardStrokeColorDefault"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8),
        };
        var sysStack = new StackPanel { Spacing = 6 };
        sysStack.Children.Add(new TextBlock
        {
            Text = "SYSTEM",
            FontSize = 11,
            Foreground = ThemeBrushes.Get("AccentTextFillColorPrimaryBrush"),
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        var sysGrid = new Grid();
        sysGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        sysGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _sysTest = MakeCell("TEST"); Grid.SetRow(_sysTest, 0); sysGrid.Children.Add(_sysTest);
        _sysService = MakeCell("SERVICE"); Grid.SetRow(_sysService, 1); sysGrid.Children.Add(_sysService);
        sysStack.Children.Add(sysGrid);
        sysPanel.Child = sysStack;
        Grid.SetColumn(sysPanel, 4);
        top.Children.Add(sysPanel);

        Grid.SetRow(top, 0);
        root.Children.Add(top);

        // 下区：滑条 2 行 × 16 列，逻辑编号 ((15-col)*2 + row+1)，与 Flutter 一致
        var sliderGrid = new Grid();
        sliderGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        sliderGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        for (var c = 0; c < 16; c++) sliderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var row = 0; row < 2; row++)
        {
            for (var col = 0; col < 16; col++)
            {
                var logic = (15 - col) * 2 + (row + 1);
                var cell = MakeCell(logic.ToString());
                cell.CornerRadius = new CornerRadius(2);
                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, col);
                sliderGrid.Children.Add(cell);
                _sliderBorders[logic - 1] = cell;
            }
        }
        Grid.SetRow(sliderGrid, 1);
        root.Children.Add(sliderGrid);

        _chusanView = root;
    }

    private void RedrawChusan()
    {
        if (!_built || _chusanView is null) return;
        var vm = ViewModel;
        for (var i = 0; i < 6; i++)
        {
            SetCellActive(_airBorders[i], vm.Air[i] != 0, AirActiveBrush);
        }
        for (var i = 0; i < 32; i++)
        {
            SetCellActive(_sliderBorders[i], vm.Slider[i] != 0, SliderActiveBrush);
        }
        SetCellActive(_sideService, vm.Service, AirActiveBrush);
        SetCellActive(_sideTest, vm.Test, AirActiveBrush);
        SetCellActive(_sysTest, vm.Test, AirActiveBrush);
        SetCellActive(_sysService, vm.Service, AirActiveBrush);
    }

    // ── ttyd 文本页（ttyd.dart 等价：无数据时显示 64 行 Mock 十六进制镜像） ──

    private void BuildTtydView()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new Grid { Padding = new Thickness(12, 6, 12, 6) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new TextBlock
        {
            Text = "DEBUG TERMINAL – HEX MIRROR",
            FontSize = 11,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = ThemeBrushes.Get("TextFillColorPrimaryBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(title, 0);
        header.Children.Add(title);
        _ttydCount = new TextBlock
        {
            FontFamily = new FontFamily("Consolas"),
            FontSize = 11,
            Foreground = ThemeBrushes.Get("TextFillColorSecondaryBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(_ttydCount, 1);
        header.Children.Add(_ttydCount);
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        _ttydText = new TextBlock
        {
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            Foreground = ThemeBrushes.Get("TextFillColorPrimaryBrush"),
            Margin = new Thickness(4),
            TextWrapping = TextWrapping.NoWrap,
        };
        _ttydScroll = new ScrollViewer
        {
            Padding = new Thickness(12),
            Content = _ttydText,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        Grid.SetRow(_ttydScroll, 1);
        root.Children.Add(_ttydScroll);

        _ttydView = root;
    }

    private static List<string> MockLines() =>
        Enumerable.Range(0, 64).Select(i =>
        {
            var addr = (i * 16).ToString("X4");
            var hexLine = string.Join(" ", Enumerable.Repeat("00", 16));
            return $"{addr} | {hexLine}";
        }).ToList();

    private void UpdateTtydText()
    {
        if (_ttydText is null || _ttydCount is null) return;
        var display = ViewModel.HexLines.Count == 0 ? MockLines() : ViewModel.HexLines;
        _ttydText.Text = string.Join("\n", display);
        _ttydCount.Text = $"LINES: {display.Count}";
        try { _ttydScroll?.ChangeView(null, double.MaxValue, null); }
        catch { /* 尺寸未定时忽略 */ }
    }
}
