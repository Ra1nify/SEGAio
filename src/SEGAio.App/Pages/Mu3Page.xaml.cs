using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SEGAio.Services;
using SEGAio.ViewModels;
using Windows.UI;

namespace SEGAio.Pages;

/// <summary>
/// </summary>
public sealed partial class Mu3Page : UserControl
{
    private static readonly SolidColorBrush SquareActiveBrush = new(ColorHelper.FromArgb(255, 0x44, 0x8A, 0xFF));
    private static readonly SolidColorBrush RectActiveBrush = new(ColorHelper.FromArgb(0xB2, 0xFF, 0x52, 0x52));

    private readonly Border?[] _squareButtons = new Border?[9];
    private Border? _rectL;
    private Border? _rectR;
    private bool _built;
    private bool _subscribed;

    public RevealerViewModel ViewModel { get; }

    public Mu3Page(RevealerViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_subscribed)
        {
            ViewModel.DataUpdated += Redraw;
            _subscribed = true;
        }
        if (!_built)
        {
            _built = true;
            BuildSideButtons();
            BuildButtonLayout();
        }
        Redraw();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_subscribed)
        {
            ViewModel.DataUpdated -= Redraw;
            _subscribed = false;
        }
    }

    private Border MakeCell(string label, double width, double height, double radius, double? borderWidth = null)
    {
        var border = new Border
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(radius),
            BorderBrush = ThemeBrushes.Get("CardStrokeColorDefault"),
            BorderThickness = new Thickness(borderWidth ?? 1),
            Background = ThemeBrushes.Get("SubtleFillColorSecondaryBrush"),
            Child = new TextBlock
            {
                Text = label,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 11,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Foreground = ThemeBrushes.Get("TextFillColorSecondaryBrush"),
            },
        };
        return border;
    }

    private void BuildSideButtons()
    {
        foreach (var label in new[] { "COIN", "SERV", "TEST", "CODE" })
        {
            var cell = MakeCell(label, 70, 22, 4);
            cell.Margin = new Thickness(0, 2, 0, 2);
            SideHost.Children.Add(cell);
        }
    }

    private Border MakeSquareButton(string label, int buttonIndex)
    {
        var cell = MakeCell(label, 75, 75, 8);
        cell.Child = new TextBlock
        {
            Text = label,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 22,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            Foreground = ThemeBrushes.Get("TextFillColorSecondaryBrush"),
        };
        cell.Margin = new Thickness(4);
        _squareButtons[buttonIndex] = cell;
        return cell;
    }

    private Border MakeRectButton(string label)
    {
        var cell = MakeCell(label, 75, 170, 12, borderWidth: 2);
        cell.Background = ThemeBrushes.Get("CardBackgroundFillColorDefault");
        ((TextBlock)cell.Child).FontSize = 32;
        return cell;
    }

    private void BuildButtonLayout()
    {
        _rectL = MakeRectButton("L");
        ButtonLayoutHost.Children.Add(_rectL);
        ButtonLayoutHost.Children.Add(new Border { Width = 40 });

        var middle = new StackPanel { Spacing = 16 };
        var topRow = new StackPanel { Orientation = Orientation.Horizontal };
        topRow.Children.Add(MakeSquareButton("7", 7));
        topRow.Children.Add(new Border { Width = 140 });
        topRow.Children.Add(MakeSquareButton("8", 8));
        middle.Children.Add(topRow);

        var bottomRow = new StackPanel { Orientation = Orientation.Horizontal };
        for (var i = 1; i <= 6; i++)
        {
            bottomRow.Children.Add(MakeSquareButton(i.ToString(), i));
        }
        middle.Children.Add(bottomRow);
        ButtonLayoutHost.Children.Add(middle);
        ButtonLayoutHost.Children.Add(new Border { Width = 40 });

        _rectR = MakeRectButton("R");
        ButtonLayoutHost.Children.Add(_rectR);
    }

    public void Redraw()
    {
        if (!_built) return;
        var vm = ViewModel;
        StickText.Text = $"STICK / MENU 0 : {vm.Mu3Stick}";
        var inactiveSquare = ThemeBrushes.Get("SubtleFillColorSecondaryBrush");
        for (var i = 1; i <= 8; i++)
        {
            if (_squareButtons[i] is { } cell)
            {
                cell.Background = vm.Mu3Buttons[i] ? SquareActiveBrush : inactiveSquare;
            }
        }
        if (_rectL is not null)
            _rectL.Background = vm.Mu3Buttons[0] ? RectActiveBrush : ThemeBrushes.Get("CardBackgroundFillColorDefault");
        if (_rectR is not null)
            _rectR.Background = vm.Mu3Buttons[6] ? RectActiveBrush : ThemeBrushes.Get("CardBackgroundFillColorDefault");
    }
}
