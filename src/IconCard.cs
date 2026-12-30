using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace BssOverlay;

/// <summary>
/// Stinger og field boost som en rund nedtæller: ikonet i midten, en ring, der løber tom, og tiden nedenunder.
/// Den springer frem med et glimt, når buffen starter eller fornyes, og blinker, når den næsten er væk.
/// </summary>
public sealed class IconCard : Grid
{
    public const double Wide = 132, High = 164;
    private const double Round = 116;

    private readonly Ring _ring = new() { Width = Round, Height = Round };
    private readonly Ellipse _flash = new() { Width = Round, Height = Round, StrokeThickness = 5, Stroke = Brushes.White, Opacity = 0, RenderTransformOrigin = new Point(0.5, 0.5) };
    private readonly Outlined _time = new("", 34, FontWeights.Black), _stacks = new("", 25, FontWeights.Black), _name = new("", 15, FontWeights.Bold);
    private readonly ScaleTransform _pop = new(1, 1), _wave = new(1, 1);
    private readonly SolidColorBrush _color; private readonly double _hurry;
    private double _last = -1;
    private RowIcon? _icon;

    public IconCard(Lens lens)
    {
        Width = Wide; Height = High; _hurry = lens == Lens.Stinger ? 5 : 30;
        _color = lens switch { Lens.Stinger => Tile.Frozen(0xFF, 0x4D, 0x4D), Lens.Smoothie => Tile.Frozen(0x7C, 0xE8, 0x5C), Lens.Purple => Tile.Frozen(0xC0, 0x7A, 0xFF), _ => Tile.Frozen(0xFF, 0xC8, 0x2E) };
        var c = _color.Color;
        var glow = new RadialGradientBrush { GradientStops = { new(Color.FromArgb(170, c.R, c.G, c.B), 0.72), new(Color.FromArgb(0, c.R, c.G, c.B), 1) } }; glow.Freeze();
        var disc = new Grid { Width = Wide, Height = Wide, VerticalAlignment = VerticalAlignment.Top, RenderTransform = _pop, RenderTransformOrigin = new Point(0.5, 0.5) };
        _flash.RenderTransform = _wave;
        disc.Children.Add(new Ellipse { Fill = glow }); disc.Children.Add(_flash); disc.Children.Add(_ring);
        _stacks.HorizontalAlignment = HorizontalAlignment.Right; _stacks.VerticalAlignment = VerticalAlignment.Top; _stacks.Margin = new Thickness(0, 6, 4, 0); disc.Children.Add(_stacks);
        Children.Add(disc);
        _time.HorizontalAlignment = _name.HorizontalAlignment = HorizontalAlignment.Center; _time.VerticalAlignment = VerticalAlignment.Top; _name.VerticalAlignment = VerticalAlignment.Bottom;
        _time.Margin = new Thickness(0, 101, 0, 0); Children.Add(_time); Children.Add(_name);
    }

    /// <summary>Tiden, som den står på kortet. En tid, der kun er målt på ikonet, skrives ikke mere præcist, end den er.</summary>
    public static string Text(double? left, double duration, bool exact, double doubt = 0)
    {
        if (left is not { } s) return "ON";
        if (duration <= 60) return s < 9.95 ? s.ToString("0.0", CultureInfo.InvariantCulture) : ((int)Math.Round(s)).ToString(CultureInfo.InvariantCulture);
        int whole = (int)Math.Ceiling(s);
        if (exact) return $"{whole / 60}:{whole % 60:00}";
        if (doubt > 0.07 * duration) { int from = (int)Math.Max(0, (s - doubt) / 60), to = (int)Math.Ceiling(Math.Min(duration, s + doubt) / 60); return $"{from}-{Math.Max(to, from + 1)}m"; }
        return s >= 90 ? $"~{Math.Round(s / 60)}m" : $"~{Math.Ceiling(s / 10) * 10}s";
    }

    /// <param name="fresh">Vinduet var væk lige før.</param>
    public void Show(IconNow n, double now, bool fresh, bool sharp)
    {
        double? left = n.Left(now);
        if (_icon != n.Icon) { _icon = n.Icon; _ring.Picture = Picture(n.Icon, sharp, this); _name.Text = n.Name; fresh = true; }
        // Mere tid end før: den er fornyet.
        if (fresh || (left is { } l && _last >= 0 && l > _last + n.Duration * 0.08)) Pop();
        _last = left ?? -1;
        _time.Text = Text(left, n.Duration, n.Exact, n.Doubt); _stacks.Text = n.Stacks is > 1 and var x ? "x" + x : "";
        bool hurry = left < _hurry;
        _ring.Set(left is { } s ? Math.Clamp(s / n.Duration, 0, 1) : 1, hurry && (int)(now * 5) % 2 == 0 ? Brushes.White : _color);
    }

    private void Pop()
    {
        var spring = new DoubleAnimation(0.45, 1, TimeSpan.FromMilliseconds(420)) { EasingFunction = new BackEase { Amplitude = 0.7, EasingMode = EasingMode.EaseOut } };
        _pop.BeginAnimation(ScaleTransform.ScaleXProperty, spring); _pop.BeginAnimation(ScaleTransform.ScaleYProperty, spring);
        var wave = new DoubleAnimation(0.8, 1.16, TimeSpan.FromMilliseconds(500));
        _wave.BeginAnimation(ScaleTransform.ScaleXProperty, wave); _wave.BeginAnimation(ScaleTransform.ScaleYProperty, wave);
        _flash.BeginAnimation(OpacityProperty, new DoubleAnimation(0.95, 0, TimeSpan.FromMilliseconds(500)));
    }

    // Hvert ikon gøres kun skarpt én gang. Derefter koster kortet ingen AI.
    private static readonly ConditionalWeakTable<RowIcon, BitmapSource> Ready = [];

    private static BitmapSource Picture(RowIcon icon, bool sharp, IconCard card)
    {
        if (Ready.TryGetValue(icon, out var done)) return done;
        if (sharp) QuietWorker.Small.Run(() => Upscaler.Enlarge(icon.Pixels, RowIcon.Size, RowIcon.Size)).ContinueWith(t =>
        {
            if (!t.IsCompletedSuccessfully) return;
            var big = Make(t.Result, RowIcon.Size * Upscaler.Scale); Ready.AddOrUpdate(icon, big);
            card.Dispatcher.BeginInvoke(() => { if (card._icon == icon) card._ring.Picture = big; });
        }, TaskScheduler.Default);
        return Make(icon.Pixels, RowIcon.Size);
        static BitmapSource Make(int[] px, int size) { var b = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgr32, null, px, size * 4); b.Freeze(); return b; }
    }

    /// <summary>Til test: er det skarpe billede klar?</summary>
    internal static bool IsReady(RowIcon icon) => Ready.TryGetValue(icon, out _);

    /// <summary>Ikonet i en cirkel med ringen udenom.</summary>
    internal sealed class Ring : FrameworkElement
    {
        private const double Thick = 11;
        private static readonly Brush Back = Tile.Frozen(0x14, 0x12, 0x18), Track = Tile.Frozen(0x3E, 0x3A, 0x46);
        /// <summary>Kun ringen, uden skive bag ved.</summary>
        public bool Hollow { get; init; }
        private double _part = -1; private Brush _color = Brushes.White; private ImageBrush? _picture;

        public BitmapSource Picture { set { _picture = new ImageBrush(value) { Stretch = Stretch.UniformToFill }; RenderOptions.SetBitmapScalingMode(_picture, BitmapScalingMode.HighQuality); _picture.Freeze(); InvalidateVisual(); } }

        public void Set(double part, Brush color)
        {
            part = Math.Round(part * 180) / 180; // to grader ad gangen, så der ikke tegnes om uden grund
            if (part == _part && color == _color) return;
            (_part, _color) = (part, color); InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double all = RenderSize.Width / 2, r = all - Thick / 2 - 3; var mid = new Point(all, all);
            if (!Hollow) dc.DrawEllipse(Back, null, mid, all, all); else dc.DrawEllipse(null, Solid(Back, Thick + 6), mid, r, r);
            if (_picture is not null) dc.DrawEllipse(_picture, null, mid, all - Thick - 5, all - Thick - 5);
            dc.DrawEllipse(null, Solid(Track), mid, r, r);
            if (_part >= 0.997) dc.DrawEllipse(null, Solid(_color), mid, r, r);
            else if (_part > 0)
            {
                // Tiden, der er tilbage, slutter øverst, så ringen løber tom med uret.
                double a = (1 - _part) * 2 * Math.PI; var from = new Point(all + r * Math.Sin(a), all - r * Math.Cos(a));
                var arc = new StreamGeometry(); using (var g = arc.Open()) { g.BeginFigure(from, false, false); g.ArcTo(new Point(all, all - r), new Size(r, r), 0, _part > 0.5, SweepDirection.Clockwise, true, false); }
                arc.Freeze(); dc.DrawGeometry(null, Solid(_color), arc);
            }
            static Pen Solid(Brush b, double wide = Thick) { var p = new Pen(b, wide) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }
        }
    }
}
