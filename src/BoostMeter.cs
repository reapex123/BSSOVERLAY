using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BssOverlay;

/// <summary>Et boost, som det ser ud lige nu eller blev til sidst.</summary>
/// <param name="Spent">Honning, der er brugt undervejs. Den tæller ikke som tabt.</param>
/// <param name="AvgPollen">Pollen pr. sekund i gennemsnit. 0 i boosts, der er målt, før BSS Boost Overlay kunne det.</param>
public sealed record BoostRun(DateTime When, double Seconds, long? Start, long? End, long Spent, long PeakHoney, long PeakPollen, long AvgPollen = 0)
{
    public long? Earned => End - Start + Spent;
    /// <summary>Honning pr. sekund i gennemsnit: alt det, man har tjent, delt med tiden.</summary>
    public long AvgHoney => Earned is { } e && Seconds >= 1 ? (long)(e / Seconds) : 0;

    public static string Full(long? n) => n is { } v ? v.ToString("N0", CultureInfo.InvariantCulture) : "-";
    public static string PerSecond(long n) => n > 0 ? Full(n) : "-";
    public static string Time(double seconds) { var t = TimeSpan.FromSeconds(Math.Max(0, seconds)); return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss"); }

    /// <summary>Kort som i spillet: 5.93B.</summary>
    public static string Short(long? n)
    {
        if (n is not { } v) return "-";
        foreach (var (size, name) in new[] { (1e15, "Qd"), (1e12, "T"), (1e9, "B"), (1e6, "M"), (1e3, "K") })
            if (Math.Abs(v) >= size) return (Math.Truncate(v / size * 100) / 100).ToString("0.##", CultureInfo.InvariantCulture) + name;
        return v.ToString(CultureInfo.InvariantCulture);
    }
}

/// <summary>
/// Måler et boost fra brugeren trykker start, til han trykker stop: honning før og efter og det højeste pr. sekund.
/// Læserens tråd fodrer den med tal, og menuen og vinduet på skærmen viser dem.
/// </summary>
public sealed class BoostMeter
{
    private readonly object _lock = new();
    private long? _start, _end, _before; private long _spent; private double _from, _to = double.NegativeInfinity; private DateTime _when;
    private readonly TrueRate _honey = new(), _pollen = new(); private readonly BoostCurve _curve = new(); private double _fed;
    // Tallene lige nu følges hele tiden, også når der ikke er et boost i gang.
    private readonly TrueRate _hps = new(), _pps = new();
    private bool _running, _any; private int _odd;
    /// <summary>Falder honningen, eller hopper den langt, skal det nye tal ses så mange gange i træk (knap to sekunder), før det tæller.</summary>
    private const int Sure = 12;

    public bool Running { get { lock (_lock) return _running; } }
    /// <summary>Er der noget at vise: et boost i gang eller et, der er slut?</summary>
    public bool Any { get { lock (_lock) return _any; } }
    /// <summary>Hvornår det sidste boost sluttede.</summary>
    public double Ended { get { lock (_lock) return _running ? double.PositiveInfinity : _to; } }

    public void Start(double now)
    {
        lock (_lock) { _running = _any = true; _start = _end = _before = null; _spent = 0; _odd = 0; _from = now; _when = DateTime.Now; _honey.Clear(); _pollen.Clear(); _curve.Clear(); _fed = now; }
    }

    public BoostRun Stop(double now)
    {
        lock (_lock) { _running = false; _to = now; return Now(now); }
    }

    public BoostRun Now(double now)
    {
        lock (_lock) return new BoostRun(_when, (_running ? now : _to) - _from, _start, _end, _spent, _honey.Best, _pollen.Best, _pollen.Average);
    }

    /// <summary>HPS og PPS lige nu og kurven indtil nu.</summary>
    public BoostLive Live(double now)
    {
        lock (_lock) return new BoostLive(_hps.Now(now), _pps.Now(now), _curve.Honey, _curve.Pollen, _hps.InGame(now), _pps.InGame(now));
    }

    /// <param name="time">Læserens ur. Mangler det, er der gået en tiendedel af et sekund.</param>
    public void Feed(HoneyRead read, double? time = null)
    {
        lock (_lock)
        {
            double now = _fed = time ?? _fed + 0.1; _hps.Feed(read.HoneyRate, now); _pps.Feed(read.PollenRate, now);
            if (!_running) return;
            if (read.Honey is { } h)
            {
                // Et tal tæller først, når det næste passer med det. Et enkelt fejllæst ciffer må aldrig blive til honning, man har tjent eller brugt.
                if (_before is { } b && Near(h, b))
                {
                    if (_end is not { } old) { _start = b; _end = h; }
                    else if (h >= old && Near(h, old)) { _end = h; _odd = 0; }
                    else if (++_odd >= Sure) { if (h < old) _spent += old - h; _end = h; _odd = 0; }
                }
                else _odd = 0;
                _before = h;
            }
            _honey.Feed(read.HoneyRate, now); _pollen.Feed(read.PollenRate, now);
            if (_honey.Now(now) is not null || _pollen.Now(now) is not null) _curve.Add(now - _from, _honey.Now(now), _pollen.Now(now));
        }
    }

    private static bool Near(long a, long b) => Math.Abs(a - b) <= Math.Max(b / 50, 1_000_000);
}

/// <summary>Kurven for et boost: ét punkt for hvert lille stykke tid.</summary>
public sealed class BoostCurve
{
    private const int Most = 160;
    private readonly List<(double Honey, double Pollen)> _points = [];
    /// <summary>Sekunder mellem punkterne. Bliver boostet langt, lægges de sammen to og to.</summary>
    public double Step { get; private set; } = 1;
    public void Clear() { _points.Clear(); Step = 1; }

    public void Add(double seconds, long? honey, long? pollen)
    {
        if (seconds < _points.Count * Step) return;
        var last = _points.Count > 0 ? _points[^1] : default; var next = (honey ?? last.Honey, pollen ?? last.Pollen);
        // Kunne tallet ikke læses et stykke tid, er der en lige streg over hullet.
        while (_points.Count * Step <= seconds)
        {
            _points.Add(next);
            if (_points.Count < Most) continue;
            for (int i = 0; i < Most / 2; i++) _points[i] = ((_points[2 * i].Honey + _points[2 * i + 1].Honey) / 2, (_points[2 * i].Pollen + _points[2 * i + 1].Pollen) / 2);
            _points.RemoveRange(Most / 2, Most / 2); Step *= 2;
        }
    }

    public double[] Honey => [.. _points.Select(p => p.Honey)];
    public double[] Pollen => [.. _points.Select(p => p.Pollen)];
}

/// <summary>Tallene lige nu og kurverne til dem.</summary>
/// <param name="GameHps">Det tal, der står i spillet. Det er udglattet og halter efter.</param>
public sealed record BoostLive(long? Hps, long? Pps, double[] Honey, double[] Pollen, long? GameHps = null, long? GamePps = null)
{
    public static readonly BoostLive None = new(null, null, [], []);
}

/// <summary>En lille kurve uden tal på. Den begynder altid ved nul, så højden kan sammenlignes.</summary>
public sealed class Spark : FrameworkElement
{
    private readonly Pen _line; private readonly Brush _under; private double[] _values = [];
    public Spark(Brush color)
    {
        _line = new Pen(color, 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; _line.Freeze();
        _under = color.Clone(); _under.Opacity = 0.25; _under.Freeze(); IsHitTestVisible = false; Height = 34;
    }

    public void Show(double[] values) { if (values.AsSpan().SequenceEqual(_values)) return; _values = values; InvalidateVisual(); }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight - 3, most = _values.Length == 0 ? 0 : _values.Max(); if (w < 4 || h < 4) return;
        if (_values.Length < 2 || most <= 0) { dc.DrawLine(_line, new Point(1, h + 1), new Point(w - 1, h + 1)); return; }
        Point At(int i) => new(1 + (w - 2) * i / (_values.Length - 1), 1.5 + h - h * _values[i] / most);
        var area = new StreamGeometry(); var line = new StreamGeometry();
        using (var a = area.Open()) { a.BeginFigure(new Point(1, h + 1.5), true, true); for (int i = 0; i < _values.Length; i++) a.LineTo(At(i), true, false); a.LineTo(new Point(w - 1, h + 1.5), true, false); }
        using (var l = line.Open()) { l.BeginFigure(At(0), false, false); for (int i = 1; i < _values.Length; i++) l.LineTo(At(i), true, true); }
        dc.DrawGeometry(_under, null, area); dc.DrawGeometry(null, _line, line);
    }
}
/// <summary>De sidste boosts, gemt i en lille fil ved siden af indstillingerne.</summary>
public sealed class BoostLog
{
    public const int Max = 10;
    private readonly string? _path;
    public List<BoostRun> All { get; } = [];

    public BoostLog(string? path = null)
    {
        _path = path ?? (Settings.TestMode ? null : Path.Combine(Path.GetDirectoryName(Settings.FilePath)!, "boosts.json"));
        try { if (File.Exists(_path)) All.AddRange((JsonSerializer.Deserialize<List<BoostRun?>>(File.ReadAllText(_path)) ?? []).OfType<BoostRun>().Take(Max)); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { } // så begynder listen bare forfra
    }

    public void Add(BoostRun run)
    {
        All.Insert(0, run); if (All.Count > Max) All.RemoveRange(Max, All.Count - Max);
        Save();
    }

    public void Clear() { All.Clear(); Save(); }

    private void Save()
    {
        if (_path is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path + ".new", JsonSerializer.Serialize(All)); File.Move(_path + ".new", _path, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // listen huskes så bare ikke til næste gang
    }
}

/// <summary>Boostet på skærmen, mens det kører, og lidt efter.</summary>
public sealed class BoostWindow : FloatingWindow
{
    /// <summary>Så længe bliver resultatet stående, når boostet er slut.</summary>
    public const double Stays = 60;
    private readonly Settings _settings;
    private readonly Viewbox _scale;
    private readonly Outlined _title = new("", 22, FontWeights.Black), _time = new("", 22, FontWeights.Black), _earned = new("", 38, FontWeights.Black);
    private readonly Outlined[] _values = [.. Enumerable.Range(0, 2).Select(_ => new Outlined("", 18) { HorizontalAlignment = HorizontalAlignment.Right })];
    private readonly Outlined[] _now = [.. Enumerable.Range(0, 2).Select(_ => new Outlined("", 29, FontWeights.Black) { HorizontalAlignment = HorizontalAlignment.Left })];
    private readonly Outlined[] _rates = [.. Enumerable.Range(0, 4).Select(_ => new Outlined("", 16) { HorizontalAlignment = HorizontalAlignment.Right })];
    private readonly Spark[] _curves = [new(Gold), new(White)];
    private readonly Outlined _second = new("End honey", 16) { HorizontalAlignment = HorizontalAlignment.Left };
    private readonly System.Windows.Shapes.Ellipse _dot = new() { Width = 13, Height = 13, Margin = new Thickness(0, 0, 8, 3), VerticalAlignment = VerticalAlignment.Center };
    internal static readonly Brush Gold = Tile.Frozen(0xFF, 0xD2, 0x3E), White = Tile.Frozen(0xF2, 0xF6, 0xF8);
    private static readonly Brush Red = Tile.Frozen(0xFF, 0x3B, 0x3B), Dim = Tile.Frozen(0x7A, 0x22, 0x22), Done = Tile.Frozen(0x6F, 0xFF, 0x5C);

    public BoostWindow(Settings settings)
    {
        _settings = settings; Title = "BSS Boost Overlay boost";
        var head = new DockPanel { LastChildFill = false };
        var left = new StackPanel { Orientation = Orientation.Horizontal }; left.Children.Add(_dot); left.Children.Add(_title);
        DockPanel.SetDock(_time, Dock.Right); head.Children.Add(_time); head.Children.Add(left);
        var grid = new Grid { Margin = new Thickness(0, 2, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); grid.ColumnDefinitions.Add(new ColumnDefinition());
        string[] names = ["Start honey", ""];
        for (int i = 0; i < 2; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition());
            var name = i == 1 ? _second : new Outlined(names[i], 16) { HorizontalAlignment = HorizontalAlignment.Left };
            Grid.SetRow(name, i); Grid.SetRow(_values[i], i); Grid.SetColumn(_values[i], 1); grid.Children.Add(name); grid.Children.Add(_values[i]);
        }
        // HPS og PPS ved siden af hinanden, hver med sin egen kurve: de er så forskellige i størrelse, at den ene ville blive flad i den andens.
        var rates = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(-7, 0, -7, 4) };
        for (int i = 0; i < 2; i++)
        {
            var side = new StackPanel { Margin = new Thickness(7, 0, 7, 0) };
            side.Children.Add(new Outlined(i == 0 ? "Honey per second" : "Pollen per second", 14.5, FontWeights.Black) { HorizontalAlignment = HorizontalAlignment.Left }); side.Children.Add(_now[i]);
            for (int j = 0; j < 2; j++)
            {
                var line = new Grid(); line.Children.Add(new Outlined(j == 0 ? "Average" : "Peak", 15) { HorizontalAlignment = HorizontalAlignment.Left }); line.Children.Add(_rates[2 * i + j]); side.Children.Add(line);
            }
            _curves[i].Margin = new Thickness(0, 3, 0, 0); side.Children.Add(_curves[i]); rates.Children.Add(side);
        }
        var all = new StackPanel(); all.Children.Add(head); all.Children.Add(_earned); all.Children.Add(rates); all.Children.Add(grid);
        _scale = new Viewbox { Child = new Border { Child = all, Width = 330, Padding = new Thickness(14, 9, 14, 9), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(3), BorderBrush = Theme.Accent, Background = Theme.TileBack } };
        Body = _scale;
        PlaceBoost();
    }

    public void PlaceBoost() => Place(_settings.BoostLeft, _settings.BoostTop, 24, SystemParameters.PrimaryScreenHeight * 0.42);

    protected override void Moved(double left, double top) { _settings.BoostLeft = left; _settings.BoostTop = top; }

    /// <param name="now">Læserens ur.</param>
    public void Update(BoostMeter meter, double now)
    {
        bool fresh = meter.Running || (meter.Any && now - meter.Ended < Stays);
        bool show = Moving || (_settings.ShowBoost && (fresh || _settings.Demo));
        if (show)
        {
            var run = fresh ? meter.Now(now) : Example; var live = fresh ? meter.Live(now) : ExampleLive; bool on = fresh ? meter.Running : true;
            _title.Text = on ? "BOOST" : "BOOST DONE"; _time.Text = BoostRun.Time(run.Seconds);
            _dot.Fill = !on ? Done : (int)(now * 2) % 2 == 0 ? Red : Dim;
            _earned.Text = run.Earned is { } e ? $"+{BoostRun.Short(e)} honey" : "Looking for honey";
            _second.Text = on ? "Honey now" : "End honey";
            _values[0].Text = BoostRun.Full(run.Start); _values[1].Text = BoostRun.Full(run.End);
            _now[0].Text = BoostRun.Short(on ? live.Hps : run.AvgHoney); _now[1].Text = BoostRun.Short(on ? live.Pps : run.AvgPollen);
            foreach (var (box, n) in _rates.Zip(new[] { run.AvgHoney, run.PeakHoney, run.AvgPollen, run.PeakPollen })) box.Text = n > 0 ? BoostRun.Short(n) : "-";
            _curves[0].Show(live.Honey); _curves[1].Show(live.Pollen);
            _scale.Width = 330 * _settings.BoostSize / 100;
        }
        if (show != IsVisible) { if (show) Show(); else Hide(); }
    }

    /// <summary>Opdigtede tal, så man kan se og flytte vinduet uden at booste.</summary>
    private static readonly BoostRun Example = new(DateTime.MinValue, 154, 175_333_611_296_337, 175_339_543_803_454, 0, 89_441_314, 57_257_082, 31_206_500);
    private static readonly BoostLive ExampleLive = new(64_812_450, 41_300_200, Wave(0), Wave(1.4));
    private static double[] Wave(double at) => [.. Enumerable.Range(0, 90).Select(i => 30 + 0.5 * i + 14 * Math.Sin(i / 6.0 + at) + 6 * Math.Sin(i / 2.3 + at))];
}
