using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using SEGAio.Services;
using SEGAio.ViewModels;
using Windows.UI;

namespace SEGAio.Pages;

/// <summary>
/// Spike：Chusan 家族预览页。格子在 Loaded 时一次性建好（AIR 6 + slider 32），
/// 数据到达时只更新填充色——与 Flutter 版 CustomPaint/布局逻辑对应。
/// </summary>
public sealed partial class RevealerPage : Page
{
    // 与 Flutter 版一致的单点亮态色常量
    private static readonly SolidColorBrush AirActiveBrush = new(ColorHelper.FromArgb(255, 0x18, 0xFF, 0xFF));
    private static readonly SolidColorBrush SliderActiveBrush = new(ColorHelper.FromArgb(255, 0xFF, 0xD7, 0x40));

    private readonly Rectangle[] _airRects = new Rectangle[6];
    private readonly Rectangle[] _sliderRects = new Rectangle[32];
    private bool _built;

    public RevealerViewModel ViewModel => RevealerViewModel.Shared;

    public RevealerPage()
    {
        InitializeComponent();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.AttachDispatcher(DispatcherQueue.GetForCurrentThread());
        ViewModel.DataUpdated += Redraw;
        if (_built) return;
        _built = true;

        var stroke = ThemeBrushes.Get("CardStrokeColorDefault");

        // AIR：左列 6 格
        for (var i = 0; i < 6; i++)
        {
            var rect = new Rectangle
            {
                Width = 150,
                Height = 44,
                Stroke = stroke,
                StrokeThickness = 1,
                RadiusX = 4,
                RadiusY = 4,
            };
            Canvas.SetLeft(rect, 8);
            Canvas.SetTop(rect, 8 + i * 52);
            Board.Children.Add(rect);
            _airRects[i] = rect;

            var label = new TextBlock
            {
                Text = $"AIR {i + 1}",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            label.SetValue(Canvas.LeftProperty, 8.0);
            label.SetValue(Canvas.TopProperty, 8.0 + i * 52 + 12);
            label.Width = 150;
            label.TextAlignment = TextAlignment.Center;
            Board.Children.Add(label);
        }

        // Slider：2 行 × 16 列，逻辑编号与 Flutter 版一致 ((15-col)*2 + row+1)
        for (var row = 0; row < 2; row++)
        {
            for (var col = 0; col < 16; col++)
            {
                var logic = (15 - col) * 2 + (row + 1);
                var rect = new Rectangle
                {
                    Width = 40,
                    Height = 170,
                    Stroke = stroke,
                    StrokeThickness = 1,
                    RadiusX = 3,
                    RadiusY = 3,
                };
                Canvas.SetLeft(rect, 180 + col * 44);
                Canvas.SetTop(rect, 8 + row * 182);
                Board.Children.Add(rect);
                _sliderRects[logic - 1] = rect;

                var label = new TextBlock
                {
                    Text = logic.ToString(),
                    Width = 40,
                    TextAlignment = TextAlignment.Center,
                };
                Canvas.SetLeft(label, 180 + col * 44);
                Canvas.SetTop(label, 8 + row * 182 + 76);
                Board.Children.Add(label);
            }
        }

        Redraw();
    }

    private void OnPreviewToggled(object sender, RoutedEventArgs e)
    {
        if (PreviewToggle.IsOn)
        {
            ViewModel.Start("chusan", "Rustnithm");
        }
        else
        {
            ViewModel.Stop();
        }
    }

    private void Redraw()
    {
        if (!_built) return;
        // DataUpdated 已在 UI 线程触发（VM 内 DispatcherQueue 封送）
        for (var i = 0; i < 6; i++)
        {
            _airRects[i].Fill = ViewModel.Air[i] != 0 ? AirActiveBrush : null;
        }
        for (var i = 0; i < 32; i++)
        {
            _sliderRects[i].Fill = ViewModel.Slider[i] != 0 ? SliderActiveBrush : null;
        }
    }
}
