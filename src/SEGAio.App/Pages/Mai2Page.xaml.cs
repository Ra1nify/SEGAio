using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PathShape = Microsoft.UI.Xaml.Shapes.Path;
using SEGAio.Services;
using SEGAio.ViewModels;
using Windows.Foundation;
using Windows.UI;

namespace SEGAio.Pages;

/// <summary>
/// </summary>
public sealed partial class Mai2Page : UserControl
{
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

    private const double ArcStepRad = Math.PI / 360.0;

    private static readonly Color InactiveDark = ColorHelper.FromArgb(0xCC, 0xDD, 0xE3, 0xEE);
    private static readonly Color InactiveLight = ColorHelper.FromArgb(0xCC, 0x64, 0x74, 0x8B);
    private static readonly Color LabelWhite = ColorHelper.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
    private static readonly Color LabelInactiveLight = ColorHelper.FromArgb(0xFF, 0xF0, 0xF4, 0xFF);

    private bool _subscribed;

    public RevealerViewModel ViewModel { get; }

    public Mai2Page(RevealerViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        ActualThemeChanged += OnActualThemeChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_subscribed)
        {
            ViewModel.DataUpdated += Redraw;
            _subscribed = true;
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

    private void OnActualThemeChanged(FrameworkElement sender, object args) => Redraw();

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

    private static Brush ResolveSheetBrush()
    {
        try { return ThemeBrushes.Get("SolidBackgroundFillColorBaseBrush"); }
        catch
        {
            try { return ThemeBrushes.Get("SolidBackgroundFillColorBase"); }
            catch { return ThemeBrushes.Get("CardBackgroundFillColorDefault"); }
        }
    }

    public void Redraw()
    {
        var side = Board.Width;
        if (side <= 0) return;
        Board.Children.Clear();

        var vm = ViewModel;
        var isDark = ActualTheme == ElementTheme.Dark;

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
        var clearBrush = ResolveSheetBrush();
        Board.Background = clearBrush;

        Point Polar(double radius, double angle) =>
            new(cx + radius * Math.Cos(angle), cy + radius * Math.Sin(angle));

        List<Point> Oct(double radius, double a0) =>
            Enumerable.Range(0, 8).Select(k => Polar(radius, a0 + k * Math.PI / 4)).ToList();

        List<Point> Square(double radius, double a0) =>
            Enumerable.Range(0, 4).Select(k => Polar(radius, a0 + k * Math.PI / 2)).ToList();

        var cOct = Oct(rC, -Math.PI / 2 + Math.PI / 8);
        var bOct = Oct(rB, -Math.PI / 2);
        var bgOct = Oct(rBG, -Math.PI / 2);

        Point RayPolyHit(List<Point> poly, double angle)
        {
            var ux = Math.Cos(angle);
            var uy = Math.Sin(angle);
            var best = double.PositiveInfinity;
            var bestPt = Polar(rOut, angle);
            for (var i = 0; i < poly.Count; i++)
            {
                var p1 = poly[i];
                var p2 = poly[(i + 1) % poly.Count];
                var v1x = p1.X - cx;
                var v1y = p1.Y - cy;
                var ex = p2.X - p1.X;
                var ey = p2.Y - p1.Y;
                var denom = ux * ey - uy * ex;
                if (Math.Abs(denom) < 1e-12) continue;
                var t = (v1x * ey - v1y * ex) / denom;
                var s = (v1x * uy - v1y * ux) / denom;
                if (t > 0 && s >= -1e-9 && s <= 1 + 1e-9 && t < best)
                {
                    best = t;
                    bestPt = new Point(cx + t * ux, cy + t * uy);
                }
            }
            return bestPt;
        }

        List<Point> PolyChain(List<Point> poly, double start, double sweep)
        {
            var chain = new List<(double Rel, Point Pt)>
            {
                (0.0, RayPolyHit(poly, start)),
                (sweep, RayPolyHit(poly, start + sweep)),
            };
            foreach (var v in poly)
            {
                var rel = Math.Atan2(v.Y - cy, v.X - cx) - start;
                rel %= 2 * Math.PI;
                if (rel < 0) rel += 2 * Math.PI;
                if (rel > 1e-12 && rel < sweep - 1e-12) chain.Add((rel, v));
            }
            chain.Sort((a, b) => a.Rel.CompareTo(b.Rel));
            return chain.Select(c => c.Pt).ToList();
        }

        List<Point> AdOutline(double start, double sweep)
        {
            var steps = Math.Max(2, (int)Math.Ceiling(sweep / ArcStepRad));
            var pts = new List<Point>(steps + 4);
            for (var k = 0; k <= steps; k++)
                pts.Add(Polar(rOut, start + sweep * k / steps));
            var inner = PolyChain(bgOct, start, sweep);
            for (var k = inner.Count - 1; k >= 0; k--) pts.Add(inner[k]);
            return pts;
        }

        List<Point> BOutline(double ai)
        {
            var pts = PolyChain(bOct, ai, Math.PI / 4);
            var inner = PolyChain(cOct, ai, Math.PI / 4);
            for (var k = inner.Count - 1; k >= 0; k--) pts.Add(inner[k]);
            return pts;
        }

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

        PointCollection ToPoints(IEnumerable<Point> pts)
        {
            var pc = new PointCollection();
            foreach (var p in pts) pc.Add(p);
            return pc;
        }

        PathGeometry ClosedGeo(IReadOnlyList<Point> pts)
        {
            var fig = new PathFigure { StartPoint = pts[0], IsClosed = true, IsFilled = true };
            if (pts.Count > 1)
                fig.Segments.Add(new PolyLineSegment { Points = ToPoints(pts.Skip(1)) });
            var geo = new PathGeometry { FillRule = FillRule.Nonzero };
            geo.Figures.Add(fig);
            return geo;
        }

        void AddLayer(PathGeometry geo, Brush? fill, Brush? stroke = null)
        {
            var path = new PathShape
            {
                Data = geo,
                Fill = fill,
                Stretch = Stretch.None,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
            };
            if (stroke is not null)
            {
                path.Stroke = stroke;
                path.StrokeThickness = sw;
            }
            Board.Children.Add(path);
        }

        var bits = vm.Mai2Bits;
        bool Bit(byte b, int i) => ((b >> i) & 1) == 1;

        var labels = new List<LabelSpec>();
        var rLbl = (rBG + rOut) * 0.5;

        var adGeos = new List<(PathGeometry Geo, bool Active)>();
        var bGeos = new List<(PathGeometry Geo, bool Active)>();
        var eGeos = new List<(PathGeometry Geo, bool Active)>();

        for (var i = 0; i < 8; i++)
        {
            var ai = -Math.PI / 2 + i * Math.PI / 4;
            var bi = ai + Math.PI / 8;

            adGeos.Add((ClosedGeo(AdOutline(ai - KDH, KDH * 2.0)), Bit(bits[3], i)));
            labels.Add(new LabelSpec(cx + rLbl * Math.Cos(ai), cy + rLbl * Math.Sin(ai),
                $"D{i + 1}", fnt * 0.46, Bit(bits[3], i)));

            adGeos.Add((ClosedGeo(AdOutline(bi - KAH, KAH * 2.0)), Bit(bits[0], i)));
            labels.Add(new LabelSpec(cx + rLbl * Math.Cos(bi), cy + rLbl * Math.Sin(bi),
                $"A{i + 1}", fnt * 0.62, Bit(bits[0], i)));

            bGeos.Add((ClosedGeo(BOutline(ai)), Bit(bits[1], i)));
            labels.Add(new LabelSpec(cx + rB * 0.72 * Math.Cos(bi), cy + rB * 0.72 * Math.Sin(bi),
                $"B{i + 1}", fnt * 0.50, Bit(bits[1], i)));

            var ecx = cx + rE * Math.Cos(ai);
            var ecy = cy + rE * Math.Sin(ai);
            var ePts = new List<Point>();
            for (var j = 0; j < 4; j++)
            {
                var ca = ai + j * Math.PI / 2;
                ePts.Add(new Point(ecx + eH * Math.Cos(ca), ecy + eH * Math.Sin(ca)));
            }
            eGeos.Add((ClosedGeo(ePts), Bit(bits[4], i)));
            labels.Add(new LabelSpec(ecx, ecy, $"E{i + 1}", fnt * 0.36, Bit(bits[4], i)));
        }

        var cRightGeo = ClosedGeo(ClipHalf(cOct, keepRight: true));
        var cLeftGeo = ClosedGeo(ClipHalf(cOct, keepRight: false));
        var cGeos = new List<(PathGeometry Geo, bool Active)>
        {
            (cRightGeo, Bit(bits[2], 0)),
            (cLeftGeo, Bit(bits[2], 1)),
        };
        labels.Add(new LabelSpec(cx + rC * 0.42, cy, "C1", fnt * 0.60, Bit(bits[2], 0)));
        labels.Add(new LabelSpec(cx - rC * 0.42, cy, "C2", fnt * 0.60, Bit(bits[2], 1)));

        var sunGeo = new PathGeometry { FillRule = FillRule.Nonzero };
        foreach (var sq in new[] { Square(rSun, -Math.PI / 2), Square(rSun, -Math.PI / 2 + Math.PI / 4) })
        {
            sunGeo.Figures.Add(new PathFigure
            {
                StartPoint = sq[0],
                IsClosed = true,
                IsFilled = true,
                Segments = { new PolyLineSegment { Points = ToPoints(sq.Skip(1)) } },
            });
        }

        foreach (var (geo, on) in adGeos) AddLayer(geo, on ? active : inactive);
        foreach (var (geo, on) in bGeos) AddLayer(geo, on ? active : inactive);
        AddLayer(sunGeo, clearBrush);                                             // clearF(sunShape)
        foreach (var (geo, on) in cGeos) AddLayer(geo, on ? active : inactive);
        foreach (var (geo, _) in adGeos) AddLayer(geo, null, clearBrush);
        foreach (var (geo, _) in bGeos) AddLayer(geo, null, clearBrush);
        foreach (var (geo, _) in cGeos) AddLayer(geo, null, clearBrush);
        foreach (var (geo, _) in eGeos) AddLayer(geo, clearBrush);
        foreach (var (geo, on) in eGeos) AddLayer(geo, on ? active : inactive);
        foreach (var (geo, _) in eGeos) AddLayer(geo, null, clearBrush);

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
        byte Chan(byte a) => (byte)Math.Round(a + (255 - a) * 0.25, MidpointRounding.AwayFromZero);
        return ColorHelper.FromArgb(255, Chan(accent.R), Chan(accent.G), Chan(accent.B));
    }
}
