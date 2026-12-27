using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using SEGAio.Services;
using SEGAio.ViewModels;
using Windows.Foundation;
using Windows.UI;

namespace SEGAio.Pages;

/// <summary>
/// Mai2 家族预览页（平移自 lib/revealer/mai2/mai2.dart 的 Mai2Painter）：
/// 外圈 A/D 扇区、B 八边形环区、中央太阳纹（两正方形并集挖空）、C 八边形左右半、
/// E 菱形点阵，几何常数与 Flutter 版逐字一致（kRC…kSW）。
/// WinUI 无 destination-out 混合模式，Flutter 的透明挖空/描边留白以卡片背景色
/// 填充/描边近似（几何不变，仅混合方式简化）。亮态填充取主题 Accent 色，
/// 深色模式按 Flutter 向白色混 25%；非亮态/标签灰取 Flutter painter 常量。
/// 数据取自 RevealerViewModel.Mai2Bits（5 字节位图 [A,B,C,D,E]）。
/// </summary>
public sealed partial class Mai2Page : UserControl
{
    // 与 Flutter Mai2Painter 完全一致的归一化几何常数（半径以 R 为单位）
    private const double KRC = 0.175;
    private const double KRSun = 0.320;
    private const double KRB = 0.555;
    private const double KRBG = 0.648;
    private const double KROUT = 0.950;
    private const double KRE = (KRB + KRBG) / 2.0;
    private const double KEH = (KRBG - KRB) * 1.80;
    private const double KDH = Math.PI / 24.0;
    private const double KAH = Math.PI / 12.0;
    private const double KSW = 0.018;

    private static readonly Color InactiveDark = ColorHelper.FromArgb(0xCC, 0xDD, 0xE3, 0xEE);
    private static readonly Color InactiveLight = ColorHelper.FromArgb(0xCC, 0x64, 0x74, 0x8B);
    private static readonly Color LabelWhite = ColorHelper.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
    private static readonly Color LabelInactiveLight = ColorHelper.FromArgb(0xFF, 0xF0, 0xF4, 0xFF);

    private bool _subscribed;

    public Mai2Page()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        RevealerViewModel.Shared.AttachDispatcher(DispatcherQueue.GetForCurrentThread());
        if (!_subscribed)
        {
            RevealerViewModel.Shared.DataUpdated += Redraw;
            _subscribed = true;
        }
        Redraw();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_subscribed)
        {
            RevealerViewModel.Shared.DataUpdated -= Redraw;
            _subscribed = false;
        }
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var size = Math.Max(0, Math.Min(e.NewSize.Width, e.NewSize.Height) - 36);
        if (Math.Abs(Board.Width - size) > 0.5)
        {
            Board.Width = size;
            Board.Height = size;
        }
        Redraw();
    }

    private readonly record struct LabelSpec(double X, double Y, string Text, double Size, bool Active);

    public void Redraw()
    {
        var side = Board.Width;
        if (side <= 0) return;
        Board.Children.Clear();

        var vm = RevealerViewModel.Shared;
        var isDark = ActualTheme == ElementTheme.Dark;
        Board.Background = null;

        var r = side / 2.0;
        var cx = side / 2.0;
        var cy = side / 2.0;
        var sw = Math.Max(1.5, r * KSW);
        var fnt = r * 0.058;

        var rC = r * KRC;
        var rSun = r * KRSun;
        var rB = r * KRB;
        var rBG = r * KRBG;
        var rOut = r * KROUT;
        var rE = r * KRE;
        var eH = r * KEH;

        var inactive = new SolidColorBrush(isDark ? InactiveDark : InactiveLight);
        var active = new SolidColorBrush(ActiveColor(isDark));
        var clearBrush = ThemeBrushes.Get("CardBackgroundFillColorDefault");

        List<Point> Oct(double radius, double a0) =>
            Enumerable.Range(0, 8).Select(k =>
            {
                var a = a0 + k * Math.PI / 4;
                return new Point(cx + radius * Math.Cos(a), cy + radius * Math.Sin(a));
            }).ToList();

        var cOct = Oct(rC, -Math.PI / 2 + Math.PI / 8);
        var bOct = Oct(rB, -Math.PI / 2);
        var bgOct = Oct(rBG, -Math.PI / 2);

        // 从中心沿 angle 射线到凸多边形边界的距离（扇区内圈半径采样用）
        double BoundaryRadius(List<Point> poly, double angle)
        {
            var ux = Math.Cos(angle);
            var uy = Math.Sin(angle);
            var best = double.PositiveInfinity;
            for (var i = 0; i < poly.Count; i++)
            {
                var p1 = poly[i];
                var p2 = poly[(i + 1) % poly.Count];
                var ex = p2.X - cx - (p1.X - cx);
                var ey = p2.Y - cy - (p1.Y - cy);
                var denom = ux * ey - uy * ex;
                if (Math.Abs(denom) < 1e-12) continue;
                var t = ((p1.X - cx) * ey - (p1.Y - cy) * ex) / denom;
                var s = ((p1.X - cx) * uy - (p1.Y - cy) * ux) / denom;
                if (t > 0 && s >= -1e-9 && s <= 1 + 1e-9 && t < best) best = t;
            }
            return double.IsPositiveInfinity(best) ? rOut : best;
        }

        // 环形扇区多边形：外弧（定半径或凸多边形边界）+ 内弧（凸多边形边界）逆序
        List<Point> AnnularSector(double a0, double a1, Func<double, double> outerR, Func<double, double> innerR)
        {
            var steps = Math.Max(2, (int)Math.Ceiling(Math.Abs(a1 - a0) / (Math.PI / 64)));
            var pts = new List<Point>();
            for (var i = 0; i <= steps; i++)
            {
                var a = a0 + (a1 - a0) * i / steps;
                var rad = outerR(a);
                pts.Add(new Point(cx + rad * Math.Cos(a), cy + rad * Math.Sin(a)));
            }
            for (var i = steps; i >= 0; i--)
            {
                var a = a0 + (a1 - a0) * i / steps;
                var rad = innerR(a);
                pts.Add(new Point(cx + rad * Math.Cos(a), cy + rad * Math.Sin(a)));
            }
            return pts;
        }

        List<Point> Square(double radius, double a0) =>
            Enumerable.Range(0, 4).Select(k =>
            {
                var a = a0 + k * Math.PI / 2;
                return new Point(cx + radius * Math.Cos(a), cy + radius * Math.Sin(a));
            }).ToList();

        // 凸多边形按竖直半平面裁剪（C 八边形左右半）
        List<Point> ClipHalf(List<Point> poly, bool keepRight)
        {
            var outPts = new List<Point>();
            bool Inside(Point p) => keepRight ? p.X >= cx - 1e-9 : p.X <= cx + 1e-9;
            Point Cross(Point a, Point b)
            {
                var t = (cx - a.X) / (b.X - a.X);
                return new Point(cx, a.Y + t * (b.Y - a.Y));
            }
            for (var i = 0; i < poly.Count; i++)
            {
                var cur = poly[i];
                var prev = poly[(i + poly.Count - 1) % poly.Count];
                var curIn = Inside(cur);
                var prevIn = Inside(prev);
                if (curIn && !prevIn) outPts.Add(Cross(prev, cur));
                if (curIn) outPts.Add(cur);
                else if (prevIn) outPts.Add(Cross(prev, cur));
            }
            return outPts;
        }

        Polygon DrawPoly(List<Point> pts, Brush fill, Brush? stroke = null, double strokeThickness = 0)
        {
            var poly = new Polygon
            {
                Fill = fill,
                Stretch = Stretch.Fill,
                StrokeLineJoin = PenLineJoin.Round,
            };
            foreach (var p in pts) poly.Points.Add(p);
            if (stroke is not null)
            {
                poly.Stroke = stroke;
                poly.StrokeThickness = strokeThickness;
            }
            Board.Children.Add(poly);
            return poly;
        }

        var bits = vm.Mai2Bits;
        bool Bit(byte b, int i) => ((b >> i) & 1) == 1;

        var labels = new List<LabelSpec>();
        var rLbl = (rBG + rOut) * 0.5;

        var adPolys = new List<(List<Point> Pts, bool Active)>();
        var bPolys = new List<(List<Point> Pts, bool Active)>();
        var ePolys = new List<(List<Point> Pts, bool Active)>();

        for (var i = 0; i < 8; i++)
        {
            var ai = -Math.PI / 2 + i * Math.PI / 4;
            var bi = ai + Math.PI / 8;

            // D：窄扇区（半宽 kDH），内圈为 bgOct 边界
            adPolys.Add((AnnularSector(ai - KDH, ai + KDH,
                _ => rOut * 1.01, a => BoundaryRadius(bgOct, a)), Bit(bits[3], i)));
            labels.Add(new LabelSpec(cx + rLbl * Math.Cos(ai), cy + rLbl * Math.Sin(ai),
                $"D{i + 1}", fnt * 0.46, Bit(bits[3], i)));

            // A：宽扇区（半宽 kAH），内圈为 bgOct 边界
            adPolys.Add((AnnularSector(bi - KAH, bi + KAH,
                _ => rOut * 1.01, a => BoundaryRadius(bgOct, a)), Bit(bits[0], i)));
            labels.Add(new LabelSpec(cx + rLbl * Math.Cos(bi), cy + rLbl * Math.Sin(bi),
                $"A{i + 1}", fnt * 0.62, Bit(bits[0], i)));

            // B：ai..ai+pi/4 环区，外圈 bOct、内圈 cOct
            bPolys.Add((AnnularSector(ai, ai + Math.PI / 4,
                a => BoundaryRadius(bOct, a), a => BoundaryRadius(cOct, a)), Bit(bits[1], i)));
            labels.Add(new LabelSpec(cx + rB * 0.72 * Math.Cos(bi), cy + rB * 0.72 * Math.Sin(bi),
                $"B{i + 1}", fnt * 0.50, Bit(bits[1], i)));

            // E：菱形（中心在 rE 处，四角沿 ai 与 ai+pi/2 方向 eH）
            var ecx = cx + rE * Math.Cos(ai);
            var ecy = cy + rE * Math.Sin(ai);
            var ePts = new List<Point>();
            for (var j = 0; j < 4; j++)
            {
                var ca = ai + j * Math.PI / 2;
                ePts.Add(new Point(ecx + eH * Math.Cos(ca), ecy + eH * Math.Sin(ca)));
            }
            ePolys.Add((ePts, Bit(bits[4], i)));
            labels.Add(new LabelSpec(ecx, ecy, $"E{i + 1}", fnt * 0.36, Bit(bits[4], i)));
        }

        // C 八边形左右半（c[0] 右=bit0，c[1] 左=bit1）
        var cRight = ClipHalf(cOct, keepRight: true);
        var cLeft = ClipHalf(cOct, keepRight: false);
        labels.Add(new LabelSpec(cx + rC * 0.42, cy, "C1", fnt * 0.60, Bit(bits[2], 0)));
        labels.Add(new LabelSpec(cx - rC * 0.42, cy, "C2", fnt * 0.60, Bit(bits[2], 1)));

        // 绘制顺序与 Flutter 一致：AD → B → 太阳纹挖空 → C → 留白描边 → E → 标签
        foreach (var (pts, on) in adPolys) DrawPoly(pts, on ? active : inactive);
        foreach (var (pts, on) in bPolys) DrawPoly(pts, on ? active : inactive);

        // 太阳纹：两个正方形并集，以背景色填充模拟 clear（WinUI 无 destination-out）
        DrawPoly(Square(rSun, -Math.PI / 2), clearBrush);
        DrawPoly(Square(rSun, -Math.PI / 2 + Math.PI / 4), clearBrush);

        DrawPoly(cRight, Bit(bits[2], 0) ? active : inactive);
        DrawPoly(cLeft, Bit(bits[2], 1) ? active : inactive);

        foreach (var (pts, _) in adPolys) DrawPoly(pts, clearBrush, clearBrush, sw);
        foreach (var (pts, _) in bPolys) DrawPoly(pts, clearBrush, clearBrush, sw);
        DrawPoly(cRight, clearBrush, clearBrush, sw);
        DrawPoly(cLeft, clearBrush, clearBrush, sw);

        // E：先以背景色放大清除再回填——此处等价为回填后背景色描边留白
        foreach (var (pts, on) in ePolys) DrawPoly(pts, on ? active : inactive, clearBrush, sw);

        foreach (var label in labels)
        {
            var tb = new TextBlock
            {
                Text = label.Text,
                FontSize = Math.Clamp(label.Size, 8, 40),
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Foreground = new SolidColorBrush(label.Active ? LabelWhite
                    : isDark ? LabelWhite : LabelInactiveLight),
            };
            tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(tb, label.X - tb.DesiredSize.Width / 2);
            Canvas.SetTop(tb, label.Y - tb.DesiredSize.Height / 2);
            Board.Children.Add(tb);
        }
    }

    private Color ActiveColor(bool isDark)
    {
        Color accent;
        try
        {
            accent = ThemeBrushes.Get("AccentFillColorDefaultBrush") is SolidColorBrush scb
                ? scb.Color
                : ColorHelper.FromArgb(0xFF, 0x4C, 0xC2, 0xFF);
        }
        catch
        {
            accent = ColorHelper.FromArgb(0xFF, 0x4C, 0xC2, 0xFF);
        }
        if (!isDark) return accent;
        // 深色模式向白色混 25%（Flutter Color.lerp(active, white, 0.25)）
        return ColorHelper.FromArgb(255,
            (byte)(accent.R + (255 - accent.R) * 0.25),
            (byte)(accent.G + (255 - accent.G) * 0.25),
            (byte)(accent.B + (255 - accent.B) * 0.25));
    }
}
