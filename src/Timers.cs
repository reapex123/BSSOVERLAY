using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BssOverlay;

/// <summary>Noget i spillet, man tager selv, og som man derefter skal vente på.</summary>
/// <param name="Minutes">Ventetiden fra wikien (bsswiki.org).</param>
/// <param name="Picture">Den ting, der viser den i menuen.</param>
/// <param name="Words">Navne, der kan stå efter "from" i spillets besked. Det første er navnet selv.</param>
/// <param name="Free">Der er også en udgave, som koster tickets og ikke har nogen ventetid, så der skal stå "Free" i beskeden.</param>
public sealed record TimerDef(string Name, int Minutes, string Picture, bool Beesmas = false, string[]? Words = null, bool Free = false)
{
    public string Wait => Minutes % 60 == 0 ? $"{Minutes / 60} hour{(Minutes == 60 ? "" : "s")}" : Minutes < 60 ? $"{Minutes} min" : $"{Minutes / 60}h {Minutes % 60}m";
}

/// <summary>Husker, hvornår hver dispenser er klar igen. Klokkeslættet gemmes, så timerne tæller videre, også mens BSS Boost Overlay er lukket.</summary>
public sealed class TimerBoard
{
    public static readonly TimerDef[] All =
    [
        new("Wealth Clock", 60, "Wealth Clock"),
        new("Honey Dispenser", 60, "bee:honey"),
        new("Treat Dispenser", 60, "Treat"),
        new("Blueberry Dispenser", 240, "Blueberry"),
        new("Strawberry Dispenser", 240, "Strawberry"),
        new("Coconut Dispenser", 240, "Coconut"),
        new("Royal Jelly Dispenser", 1320, "Royal Jelly", Free: true),
        new("Glue Dispenser", 1320, "Glue"),
        new("Ant Pass Dispenser", 120, "Ant Pass", Free: true),
        new("Robo Pass Dispenser", 1320, "Robo Pass", Free: true),
        new("Red Field Booster", 45, "Red Extract"),
        new("Blue Field Booster", 45, "Blue Extract"),
        new("Field Booster", 45, "Glitter"),
        new("Memory Match", 120, "Magic Bean"),
        new("Mega Memory Match", 240, "Star Jelly"),
        new("Night Memory Match", 480, "Night Bell"),
        new("Extreme Memory Match", 480, "Micro-Converter"),
        new("Honeystorm", 240, "Jelly Bean"),
        new("Mythic Meteor Shower", 1320, "Mythic Egg", Words: ["Mythic Meteors"]),
        new("Sticker Printer", 60, "Gold Egg"),
        new("Honeyday Candles", 240, "Honeyday Candles", true, ["Candles", "Honeyday Candle"]),
        new("Stockings", 60, "Stockings", true, ["Stocking"]),
        new("Beesmas Feast", 90, "Beesmas Feast", true, ["Beesmas Dinner"]), // i spillet hedder den Dinner (set i rigtige optagelser)
        new("Samovar", 360, "Samovar", true),
        new("Snow Machine", 120, "Snow Machine", true),
        new("Gingerbread House", 120, "Gingerbread House", true),
        new("Winter Memory Match", 240, "Snowflake", true),
        new("Onett's Lid Art", 480, "Lid Art", true, ["Lid Art"]),
        new("Honey Wreath", 30, "Honey Wreath", true),
        new("Gummy Beacon", 480, "Gummy Beacon", true),
    ];
    public static readonly string[] Usual = ["Wealth Clock", "Honey Dispenser", "Treat Dispenser", "Blueberry Dispenser", "Strawberry Dispenser", "Coconut Dispenser", "Royal Jelly Dispenser", "Glue Dispenser"];
    /// <summary>Alle dem, der kun er der i Beesmas. De slås til og fra på én gang.</summary>
    public static readonly string[] Beesmas = [.. All.Where(t => t.Beesmas).Select(t => t.Name)];

    private readonly object _lock = new();
    private readonly string? _path;
    /// <param name="End">Hvornår den er klar igen.</param>
    /// <param name="Total">Hele ventetiden i sekunder, da timeren blev startet eller rettet.</param>
    public sealed record Run(DateTime End, double Total);
    private sealed class Data { public Dictionary<string, Run>? Runs { get; set; } }
    private Dictionary<string, Run> _runs = [];
    private int _version;
    /// <summary>Skifter, hver gang en timer bliver startet eller slettet.</summary>
    public int Version { get { lock (_lock) return _version; } }
    /// <summary>Til test.</summary>
    internal Func<DateTime> Clock = () => DateTime.UtcNow;

    public TimerBoard(string? path = null)
    {
        _path = path ?? (Settings.TestMode ? null : Path.Combine(Path.GetDirectoryName(Settings.FilePath)!, "timers.json"));
        try
        {
            if (File.Exists(_path))
            {
                string text = File.ReadAllText(_path);
                if (text.Contains("\"Runs\"", StringComparison.Ordinal)) _runs = JsonSerializer.Deserialize<Data>(text)?.Runs ?? [];
                // 3.3 gemte, hvornår den blev taget, og ikke hvornår den er klar.
                else foreach (var (name, at) in JsonSerializer.Deserialize<Dictionary<string, DateTime>>(text) ?? []) if (All.FirstOrDefault(t => t.Name == name) is { } t) _runs[name] = new(at.AddMinutes(t.Minutes), t.Minutes * 60);
            }
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { } // så begynder de forfra
        foreach (string name in _runs.Where(r => r.Value is null || All.All(t => t.Name != r.Key)).Select(r => r.Key).ToArray()) _runs.Remove(name);
    }

    /// <summary>Sekunder til den er klar. 0 er klar, og null er, når vi ikke ved det, fordi den ikke er taget endnu.</summary>
    public double? Left(TimerDef t)
    {
        lock (_lock)
        {
            // Er uret på pc'en stillet tilbage, kan der aldrig være længere igen end hele ventetiden.
            return _runs.TryGetValue(t.Name, out var run) ? Math.Clamp((run.End - Clock()).TotalSeconds, 0, run.Total) : null;
        }
    }

    public void Start(TimerDef t) { lock (_lock) Set(t, t.Minutes * 60); }
    public void Clear(TimerDef t) { lock (_lock) { if (_runs.Remove(t.Name)) { _version++; Save(); } } }
    private void Set(TimerDef t, double seconds) { _runs[t.Name] = new(Clock().AddSeconds(seconds), Math.Max(seconds, t.Minutes * 60)); _version++; Save(); }

    /// <summary>Brugeren har selv skrevet, hvor længe der er igen.</summary>
    public void SetLeft(TimerDef t, double seconds) { lock (_lock) Set(t, Math.Clamp(seconds, 0, MostSeconds)); }
    private const double MostSeconds = 48 * 3600;

    /// <summary>Forstår en tid, man skriver: "45" er minutter, "1:30" er timer og minutter, "1:30:00" har sekunder med, og "1h 30m", "90m" og "30s" går også.</summary>
    public static double? Written(string text)
    {
        text = text.Trim().ToLowerInvariant().Replace('.', ':').Replace(',', ':'); if (text.Length is 0 or > 20) return null; double? sum = null;
        if (Regex.IsMatch(text, @"^\d{1,4}$")) sum = int.Parse(text, CultureInfo.InvariantCulture) * 60;
        else if (Regex.Match(text, @"^(\d{1,2}):(\d{1,2})(?::(\d{1,2}))?$") is { Success: true } c && int.Parse(c.Groups[2].Value, CultureInfo.InvariantCulture) < 60 && (!c.Groups[3].Success || int.Parse(c.Groups[3].Value, CultureInfo.InvariantCulture) < 60))
            sum = int.Parse(c.Groups[1].Value, CultureInfo.InvariantCulture) * 3600 + int.Parse(c.Groups[2].Value, CultureInfo.InvariantCulture) * 60 + (c.Groups[3].Success ? int.Parse(c.Groups[3].Value, CultureInfo.InvariantCulture) : 0);
        else if (Regex.IsMatch(text, @"^(\d{1,4}\s*(h|m|s)[a-z]*\s*)+$")) sum = Regex.Matches(text, @"(\d+)\s*(h|m|s)").Sum(p => int.Parse(p.Groups[1].Value, CultureInfo.InvariantCulture) * (p.Groups[2].Value == "h" ? 3600.0 : p.Groups[2].Value == "m" ? 60 : 1));
        return sum <= MostSeconds ? sum : null;
    }

    /// <summary>Spillet har selv skrevet, hvor længe der er igen (0 er klar). Er vores timer mere end et par sekunder forkert, rettes den.</summary>
    public bool Sync(TimerDef t, double seconds)
    {
        lock (_lock)
        {
            if (Left(t) is { } mine && Math.Abs(mine - seconds) < 3) return false;
            Set(t, seconds); return true;
        }
    }

    /// <summary>Hvilken dispenser står der i boksen? Navnet kan stå hvor som helst i teksten: "Check inside the Stockings", "Admire the Honey Wreath".</summary>
    public static TimerDef? InPrompt(string text)
    {
        var words = Regex.Replace(text, @"[^A-Za-z' ]", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries); bool free = words.Any(w => w.Equals("free", StringComparison.OrdinalIgnoreCase));
        for (int size = Math.Min(4, words.Length); size >= 1; size--)
            for (int at = 0; at + size <= words.Length; at++)
                if (Closest(string.Join(' ', words[at..(at + size)])) is { } hit) return hit.Free && !free ? null : hit;
        return null;
    }

    private static readonly Regex From = new(@"^\W{0,2}\+\s?(?<n>[\d.,lI|\s]+?)\s+[A-Za-z].*?[\(\[{]\s*[ft]ro\w{1,2}\s+(?<from>[^\)\]}]{4,})", RegexOptions.CultureInvariant),
        Self = new(@"^\W{0,2}(Activated|Serving)\b(?<rest>.+)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase),
        Not = new(@"\b(cooldown|come back|not ready|ready in|wait|requires?|need|must|locked)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>Hvilken dispenser handler beskeden om? Kun når det er en selv, der har taget den: "+5 Tickets (from Wealth Clock)".</summary>
    public static TimerDef? Match(string text)
    {
        text = Regex.Replace(text, @"\s+", " ").Trim(); if (text.Length < 8 || Not.IsMatch(text)) return null;
        if (From.Match(text) is { Success: true } m)
        {
            string from = m.Groups["from"].Value.Trim(' ', '.', ',', '"'); bool free = Regex.IsMatch(from, @"^[FE]re[eo]\b", RegexOptions.IgnoreCase); if (free) from = from[4..].Trim(); if (from.StartsWith("the ", StringComparison.OrdinalIgnoreCase)) from = from[4..];
            var best = Closest(from); if (best is null || !best.Free || free) return best;
            // Den, der koster tickets, giver altid kun én. Får man flere på én gang, er det den gratis.
            return best.Name.StartsWith("Royal", StringComparison.Ordinal) && int.TryParse(Regex.Replace(m.Groups["n"].Value, @"[^\d]", ""), NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= 2 ? best : null;
        }
        if (Self.Match(text) is not { Success: true } s) return null;
        // "Activated ..." og "Serving up some Beesmas Dinner": navnet står et sted i resten.
        var words = Regex.Replace(s.Groups["rest"].Value, @"[^A-Za-z' ]", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int size = Math.Min(4, words.Length); size >= 1; size--)
            for (int at = 0; at + size <= words.Length; at++)
                if (Closest(string.Join(' ', words[at..(at + size)])) is { Free: false } hit) return hit;
        return null;
    }

    /// <summary>Navnet, også når et enkelt bogstav er læst forkert.</summary>
    private static TimerDef? Closest(string name)
    {
        string low = name.ToLowerInvariant();
        var best = All.SelectMany(t => (t.Words ?? []).Prepend(t.Name).Select(w => (Def: t, Word: w.ToLowerInvariant()))).Select(t => (t.Def, t.Word, Far: Gain.Distance(low, t.Word))).MinBy(t => t.Far);
        return best.Far <= Math.Max(best.Word.Length >= 7 ? 1 : 0, best.Word.Length / 8) ? best.Def : null;
    }

    /// <summary>En besked er læst. Starter timeren, hvis den handler om en af dem, brugeren følger.</summary>
    /// <returns>Den, der blev startet.</returns>
    public TimerDef? Hear(string text, Func<TimerDef, bool>? follow = null)
    {
        if (Match(text) is not { } t || follow?.Invoke(t) == false) return null;
        lock (_lock)
        {
            // Man får flere beskeder fra den samme, og de bliver læst flere gange. De hører alle til den gang, den blev taget.
            if (_runs.TryGetValue(t.Name, out var run) && (run.Total - (run.End - Clock()).TotalSeconds) / 60 is >= 0 and var gone && run.End > Clock() && gone < Math.Min(10, t.Minutes / 3.0)) return null;
            Set(t, t.Minutes * 60);
        }
        return t;
    }

    public static string Text(double? left) => left is not { } s ? "--" : s <= 0 ? "READY" : s >= 3600 ? $"{(int)(s / 3600)}h {(int)(s % 3600 / 60):00}m" : s >= 60 ? $"{(int)(s / 60)}m {(int)(s % 60):00}s" : $"{Math.Ceiling(s):0}s";

    /// <summary>De valgte: først dem, der er klar, så dem, der snart er det, og til sidst dem, der ikke er taget endnu.</summary>
    public List<(TimerDef Def, double? Left)> Picked(ICollection<string> names) => [.. All.Where(t => names.Contains(t.Name)).Select(t => (t, Left(t))).OrderBy(t => t.Item2 ?? double.MaxValue)];

    private void Save()
    {
        if (_path is null) return;
        try { Directory.CreateDirectory(Path.GetDirectoryName(_path)!); File.WriteAllText(_path + ".new", JsonSerializer.Serialize(new Data { Runs = _runs })); File.Move(_path + ".new", _path, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // så prøves der igen næste gang
    }

    public static FrameworkElement Icon(TimerDef t, double size) => t.Picture.StartsWith("bee:", StringComparison.Ordinal) ? ItemPicture.Bee(t.Picture[4..], size) : ItemPicture.Of(t.Picture, size);
}

/// <summary>De valgte timere på skærmen.</summary>
public sealed class TimerWindow : FloatingWindow
{
    private const double Wide = 262;
    private static readonly Brush Ready = Tile.Frozen(0x6F, 0xFF, 0x5C), Soon = Tile.Frozen(0xFF, 0xD2, 0x3E);
    private readonly Settings _settings;
    private readonly Viewbox _scale; private readonly StackPanel _rows = new();
    private string _state = "";

    public TimerWindow(Settings settings)
    {
        _settings = settings; Title = "BSS Boost Overlay timers";
        var all = new StackPanel(); all.Children.Add(new Outlined("TIMERS", 20, FontWeights.Black) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 3) }); all.Children.Add(_rows);
        _scale = new Viewbox { Child = new Border { Child = all, Width = Wide, Padding = new Thickness(19, 13, 19, 14), CornerRadius = new CornerRadius(30), BorderThickness = new Thickness(3), BorderBrush = Theme.Accent, Background = Theme.TileBack } };
        Body = _scale; PlaceTimers();
    }

    public void PlaceTimers() => Place(_settings.TimerLeft, _settings.TimerTop, 364, SystemParameters.PrimaryScreenHeight * 0.12);
    protected override void Moved(double left, double top) { _settings.TimerLeft = left; _settings.TimerTop = top; }

    public void Update(TimerBoard board, bool game)
    {
        bool show = Moving || (_settings.ShowTimers && (game || _settings.Demo));
        if (show)
        {
            _scale.Width = Wide * _settings.TimerSize / 100;
            var list = _settings.Demo ? Example() : board.Picked(_settings.TimerItems);
            // Kun når noget ser anderledes ud, laves rækkerne om. Det er højst én gang i sekundet.
            string state = string.Join('|', list.Select(t => t.Def.Name + TimerBoard.Text(t.Left)));
            if (state != _state || _rows.Children.Count == 0) { _state = state; Fill(list); }
        }
        if (show != IsVisible) { if (show) Show(); else Hide(); }
    }

    private void Fill(List<(TimerDef Def, double? Left)> list)
    {
        _rows.Children.Clear();
        foreach (var (def, left) in list)
        {
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1), Opacity = left is null ? 0.6 : 1 };
            var time = new Outlined(TimerBoard.Text(left), 18, FontWeights.Black) { VerticalAlignment = VerticalAlignment.Center, Paint = left is <= 0 ? Ready : left is < 60 ? Soon : Brushes.White };
            DockPanel.SetDock(time, Dock.Right); row.Children.Add(time);
            var pic = TimerBoard.Icon(def, 26); pic.Margin = new Thickness(0, 0, 7, 0); DockPanel.SetDock(pic, Dock.Left); row.Children.Add(pic);
            row.Children.Add(new Viewbox { Child = new Outlined(def.Name.Replace(" Dispenser", ""), 16), Height = 20, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            _rows.Children.Add(row);
        }
        if (list.Count == 0) _rows.Children.Add(new Outlined("Pick timers in the menu", 14) { HorizontalAlignment = HorizontalAlignment.Left });
    }

    /// <summary>Opdigtede tider, så man kan se og flytte vinduet.</summary>
    private List<(TimerDef Def, double? Left)> Example()
    {
        double t = Environment.TickCount64 / 1000.0; double?[] left = [0, 48, 754, 3480, 8100, 13200, 61000, null]; int k = 0;
        return [.. TimerBoard.All.Where(d => _settings.TimerItems.Contains(d.Name)).Select(d => (d, left[k++ % left.Length] is { } s && s > 0 ? Math.Max(0, s - t % 40) : left[(k - 1) % left.Length])).OrderBy(d => d.Item2 ?? double.MaxValue)];
    }
}
