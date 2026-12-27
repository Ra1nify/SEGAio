using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SEGAio.Models;
using SEGAio.Services;
using Windows.UI;

namespace SEGAio.Controls;

public enum KeyGridLayout
{
    Auto,

    Slider32,

    Slider8,

    TouchMai2,

    Flow,
}

/// <summary>
/// </summary>
public sealed class KeyGridControl : UserControl
{
    private sealed class CellEntry
    {
        public required FieldDef Field { get; init; }
        public required string Key { get; init; }
        public required string Label { get; init; }
        public required bool IsTouch { get; init; }
        public required Button Button { get; init; }
        public required TextBlock PrimaryText { get; init; }
        public TextBlock? SecondaryText { get; init; }
    }

    private readonly Func<string, string> _getValueByKey;
    private readonly Action<string, string> _setValueByKey;
    private readonly XamlRoot? _ownerRoot;
    private readonly List<CellEntry> _cells = [];
    private bool _isScanning;

    public KeyGridControl(
        IEnumerable<(FieldDef Field, string CellLabel)> cells,
        Func<string, string> getValueByKey,
        Action<string, string> setValueByKey,
        XamlRoot? ownerRoot,
        KeyGridLayout layout = KeyGridLayout.Auto)
    {
        ArgumentNullException.ThrowIfNull(cells);
        ArgumentNullException.ThrowIfNull(getValueByKey);
        ArgumentNullException.ThrowIfNull(setValueByKey);
        _getValueByKey = getValueByKey;
        _setValueByKey = setValueByKey;
        _ownerRoot = ownerRoot;

        var cellList = cells.ToList();
        Content = ResolveLayout(layout, cellList) switch
        {
            KeyGridLayout.Slider32 => BuildSlider32(cellList),
            KeyGridLayout.Slider8 => BuildSlider8(cellList),
            KeyGridLayout.TouchMai2 => BuildTouchMai2(cellList),
            _ => BuildFlow(cellList),
        };
    }

    public void RefreshCells()
    {
        foreach (var entry in _cells) RefreshCell(entry);
    }


    private static KeyGridLayout ResolveLayout(
        KeyGridLayout layout, IReadOnlyList<(FieldDef Field, string CellLabel)> cells)
    {
        if (layout != KeyGridLayout.Auto) return layout;
        if (cells.Any(c => c.Field.Key.StartsWith("p1Touch", StringComparison.OrdinalIgnoreCase) ||
                            c.Field.Key.StartsWith("p2Touch", StringComparison.OrdinalIgnoreCase)))
            return KeyGridLayout.TouchMai2;
        if (cells.Count == 32 && cells.All(c => TryParseCellNumber(c.Field.Key, out _)))
            return KeyGridLayout.Slider32;
        if (cells.Count == 8 && cells.All(c => TryParseCellNumber(c.Field.Key, out _)))
            return KeyGridLayout.Slider8;
        return KeyGridLayout.Flow;
    }

    private static bool TryParseCellNumber(string key, out int number)
    {
        number = 0;
        return key.StartsWith("cell", StringComparison.OrdinalIgnoreCase) &&
               int.TryParse(key.AsSpan(4), out number);
    }

    private static (FieldDef Field, string CellLabel)? FindCell(
        IReadOnlyList<(FieldDef Field, string CellLabel)> cells, string key)
    {
        foreach (var cell in cells)
        {
            if (string.Equals(cell.Field.Key, key, StringComparison.OrdinalIgnoreCase)) return cell;
        }
        return null;
    }

    private static List<ColumnDefinition> StarColumns(int count)
    {
        var cols = new List<ColumnDefinition>(count);
        for (var i = 0; i < count; i++)
            cols.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        return cols;
    }

    private static Border Placeholder(double height, double margin)
    {
        return new Border
        {
            Height = height,
            Margin = new Thickness(margin),
            CornerRadius = new CornerRadius(2),
            BorderThickness = new Thickness(0.5),
            BorderBrush = StrokeBrush(),
        };
    }


    private FrameworkElement BuildSlider32(IReadOnlyList<(FieldDef Field, string CellLabel)> cells)
    {
        var stack = new StackPanel();
        for (var row = 0; row < 2; row++)
        {
            var grid = new Grid();
            foreach (var col in StarColumns(16)) grid.ColumnDefinitions.Add(col);
            for (var col = 0; col < 16; col++)
            {
                var n = (15 - col) * 2 + (row + 1);
                var key = $"cell{n}";
                var found = FindCell(cells, key);
                var cell = found is { } f
                    ? CreateSliderCell(f.Field, n.ToString())
                    : Placeholder(36, 1.5);
                Grid.SetColumn(cell, col);
                grid.Children.Add(cell);
            }
            stack.Children.Add(grid);
        }
        return stack;
    }

    private FrameworkElement BuildSlider8(IReadOnlyList<(FieldDef Field, string CellLabel)> cells)
    {
        var grid = new Grid();
        foreach (var col in StarColumns(8)) grid.ColumnDefinitions.Add(col);
        for (var i = 1; i <= 8; i++)
        {
            var found = FindCell(cells, $"cell{i}");
            var cell = found is { } f
                ? CreateSliderCell(f.Field, i.ToString())
                : Placeholder(36, 1.5);
            Grid.SetColumn(cell, i - 1);
            grid.Children.Add(cell);
        }
        return grid;
    }

    private FrameworkElement CreateSliderCell(FieldDef field, string label) =>
        CreateCell(field, label, isTouch: false);


    private FrameworkElement BuildTouchMai2(IReadOnlyList<(FieldDef Field, string CellLabel)> cells)
    {
        var outer = new Grid { ColumnSpacing = 0 };
        outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var p1 = BuildTouchPlayer(cells, "p1", "Player 1");
        Grid.SetColumn(p1, 0);
        outer.Children.Add(p1);
        var p2 = BuildTouchPlayer(cells, "p2", "Player 2");
        Grid.SetColumn(p2, 2);
        outer.Children.Add(p2);
        return outer;
    }

    private FrameworkElement BuildTouchPlayer(
        IReadOnlyList<(FieldDef Field, string CellLabel)> cells, string prefix, string title)
    {
        var stack = new StackPanel { Spacing = 0 };
        stack.Children.Add(new TextBlock
        {
            Text = title,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 4),
        });
        foreach (var row in new[] { "A", "B", "C", "D", "E" })
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            foreach (var col in StarColumns(8)) grid.ColumnDefinitions.Add(col);

            var rowLabel = new TextBlock
            {
                Text = row,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
            };
            grid.Children.Add(rowLabel);

            for (var c = 1; c <= 8; c++)
            {
                var key = $"{prefix}Touch{row}{c}";
                var found = FindCell(cells, key);
                var cell = found is { } f
                    ? CreateCell(f.Field, $"{row}{c}", isTouch: true)
                    : Placeholder(26, 1);
                Grid.SetColumn(cell, c);
                grid.Children.Add(cell);
            }
            stack.Children.Add(grid);
        }
        return stack;
    }


    private FrameworkElement BuildFlow(IReadOnlyList<(FieldDef Field, string CellLabel)> cells)
    {
        var stack = new StackPanel();
        foreach (var chunk in cells.Chunk(8))
        {
            var grid = new Grid();
            foreach (var col in StarColumns(chunk.Length)) grid.ColumnDefinitions.Add(col);
            for (var i = 0; i < chunk.Length; i++)
            {
                var cell = CreateCell(chunk[i].Field, chunk[i].CellLabel, isTouch: false);
                Grid.SetColumn(cell, i);
                grid.Children.Add(cell);
            }
            stack.Children.Add(grid);
        }
        return stack;
    }


    private FrameworkElement CreateCell(FieldDef field, string label, bool isTouch)
    {
        var primary = new TextBlock
        {
            Text = label,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        TextBlock? secondary = null;
        FrameworkElement content;
        if (isTouch)
        {
            primary.FontSize = 10;
            primary.FontWeight = FontWeights.SemiBold;
            content = primary;
        }
        else
        {
            primary.FontSize = 12;
            primary.FontWeight = FontWeights.Bold;
            secondary = new TextBlock
            {
                Text = "",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                TextAlignment = TextAlignment.Center,
                Visibility = Visibility.Collapsed,
            };
            var cellStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            cellStack.Children.Add(primary);
            cellStack.Children.Add(secondary);
            content = cellStack;
        }

        var button = new Button
        {
            Content = content,
            Height = isTouch ? 26 : 36,
            Margin = new Thickness(isTouch ? 1 : 1.5),
            Padding = new Thickness(1),
            BorderThickness = new Thickness(0.5),
            CornerRadius = new CornerRadius(isTouch ? 3 : 2),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(button, string.IsNullOrEmpty(field.Label) ? label : field.Label);

        var entry = new CellEntry
        {
            Field = field,
            Key = field.Key,
            Label = label,
            IsTouch = isTouch,
            Button = button,
            PrimaryText = primary,
            SecondaryText = secondary,
        };
        _cells.Add(entry);
        button.Click += async (_, _) => await OnCellClickedAsync(entry);
        RefreshCell(entry);
        return button;
    }

    private async Task OnCellClickedAsync(CellEntry entry)
    {
        if (_isScanning) return;
        _isScanning = true;
        try
        {
            var root = XamlRoot ?? _ownerRoot;
            if (root is null) return;
            string? hex;
            try
            {
                hex = await VkScanDialog.ShowAsync(root);
            }
            catch
            {
                return;
            }
            if (hex is not null)
            {
                _setValueByKey(entry.Key, hex);
                RefreshCell(entry);
            }
        }
        finally
        {
            _isScanning = false;
        }
    }

    private void RefreshCell(CellEntry entry)
    {
        string value;
        try { value = _getValueByKey(entry.Key) ?? ""; }
        catch { value = ""; }

        var has = value.Length > 0 && !string.Equals(value, "0x00", StringComparison.OrdinalIgnoreCase);
        var vkName = FieldRowFactory.VkNameFromHex(value);

        if (entry.IsTouch)
        {
            entry.PrimaryText.Text = has ? vkName : entry.Label;
            entry.PrimaryText.Foreground = has ? AccentTextBrush() : GreyBrush();
            entry.Button.Background = has ? WithAlpha(AccentBrush(), 38) : InactiveBrush();
            entry.Button.BorderBrush = has ? AccentBrush() : StrokeBrush();
        }
        else
        {
            entry.PrimaryText.Text = entry.Label;
            entry.PrimaryText.Foreground = has ? BlackBrush() : GreyBrush();
            if (entry.SecondaryText is not null)
            {
                entry.SecondaryText.Text = vkName;
                entry.SecondaryText.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
                entry.SecondaryText.Foreground = BlackAlphaBrush();
            }
            entry.Button.Background = has ? AmberBrush() : InactiveBrush();
            entry.Button.BorderBrush = has ? AccentBrush() : StrokeBrush();
        }
    }


    private static Brush AccentBrush() => ThemeBrushes.Get("AccentFillColorDefaultBrush");

    private static Brush AccentTextBrush() => ThemeBrushes.Get("AccentTextFillColorPrimaryBrush");

    private static Brush StrokeBrush() => ThemeBrushes.Get("CardStrokeColorDefault");

    private static Brush InactiveBrush() =>
        WithAlpha(ThemeBrushes.Get("ControlFillColorDefaultBrush"), 128);

    private static SolidColorBrush AmberBrush() =>
        new(Color.FromArgb(153, 0xFF, 0xBF, 0x00)); // Flutter 0xFFFFBF00 @ alpha 0.6

    private static SolidColorBrush GreyBrush() => new(Colors.Gray);

    private static SolidColorBrush BlackBrush() => new(Colors.Black);

    private static SolidColorBrush BlackAlphaBrush() => new(Color.FromArgb(204, 0, 0, 0));

    private static Brush WithAlpha(Brush brush, byte alpha) =>
        brush is SolidColorBrush solid
            ? new SolidColorBrush(Color.FromArgb(alpha, solid.Color.R, solid.Color.G, solid.Color.B))
            : brush;
}
