using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SEGAio.Models;
using SEGAio.Services;

namespace SEGAio.Pages;

/// <summary>
/// Spike：descriptor-driven section 渲染器。移植阶段把 Flutter 版 30 个
/// section 的字段全部转成 FieldDef 数据，由本渲染器统一生成控件
/// （Text/Path/Toggle/Combo/Vk 等 kind 一一映射到平台控件）。
/// </summary>
public sealed partial class ConfigPrototypePage : Page
{
    private static readonly (string Section, FieldDef[] Fields)[] Sections =
    [
        ("vfs",
        [
            new("vfs", "amfs", "AMFS Path", FieldKind.Path, @"D:\segatools\chusan\DEVICE\amfs"),
            new("vfs", "option", "Option Path", FieldKind.Path, @"D:\segatools\chusan\DEVICE\option"),
            new("vfs", "appdata", "AppData Path", FieldKind.Path, @"D:\segatools\chusan\DEVICE\appdata"),
        ]),
        ("aime",
        [
            new("aime", "enable", "Enable Aime", FieldKind.Toggle, DefaultBool: true),
            new("aime", "aimePath", "Aime Path", FieldKind.Text, @"DEVICE\aime.txt"),
            new("aime", "scan", "Scan Key", FieldKind.Text, "0x0D"),
        ]),
    ];

    public ConfigPrototypePage()
    {
        InitializeComponent();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (FieldsHost.Children.Count > 0) return;

        foreach (var (section, fields) in Sections)
        {
            var card = new Border
            {
                Background = ThemeBrushes.Get("CardBackgroundFillColorDefault"),
                BorderBrush = ThemeBrushes.Get("CardStrokeColorDefault"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16),
            };
            var stack = new StackPanel { Spacing = 8 };
            card.Child = stack;

            var header = new TextBlock
            {
                Text = $"[{section}]",
                Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"],
            };
            stack.Children.Add(header);

            foreach (var field in fields)
            {
                stack.Children.Add(BuildRow(field));
            }

            FieldsHost.Children.Add(card);
        }
    }

    private static FrameworkElement BuildRow(FieldDef field) =>
        field.Kind switch
        {
            FieldKind.Toggle => new ToggleSwitch
            {
                Header = field.Label,
                IsOn = field.DefaultBool,
                MinWidth = 220,
            },
            FieldKind.Path => BuildPathRow(field),
            _ => BuildTextRow(field),
        };

    private static Grid BuildGrid()
    {
        var grid = new Grid { ColumnSpacing = 16 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        return grid;
    }

    private static FrameworkElement BuildTextRow(FieldDef field)
    {
        var grid = BuildGrid();
        grid.Children.Add(new TextBlock { Text = field.Label, VerticalAlignment = VerticalAlignment.Center });
        var box = new TextBox { Text = field.DefaultValue };
        Grid.SetColumn(box, 1);
        grid.Children.Add(box);
        return grid;
    }

    private static FrameworkElement BuildPathRow(FieldDef field)
    {
        var grid = BuildGrid();
        grid.Children.Add(new TextBlock { Text = field.Label, VerticalAlignment = VerticalAlignment.Center });
        var box = new TextBox { Text = field.DefaultValue };
        Grid.SetColumn(box, 1);
        grid.Children.Add(box);
        var pick = new Button { Content = "选择…" };
        Grid.SetColumn(pick, 2);
        pick.Click += (_, _) => box.Text = @"C:\picked\directory";
        grid.Children.Add(pick);
        return grid;
    }
}
