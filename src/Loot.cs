using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BssOverlay;

/// <summary>Noget, man har fået: "+2 Soft Waxes (from Puffshroom)".</summary>
/// <param name="Amount">0, når beskeden handler om wax, men ikke er noget, man har fået. Så står hele teksten i Item.</param>
public sealed record Gain(string Item, int Amount, string Source)
{
    public bool IsWax => Regex.IsMatch(Item, @"\bwax", RegexOptions.IgnoreCase);
    /// <summary>Falsk for honning, pollen, bond og den slags, som ikke er noget, man har i sin taske.</summary>
    public bool IsThing => !Regex.IsMatch(Item, @"^(Honey|Bond|Battle Points?)$|\b(Pollen|Nectar)$", RegexOptions.IgnoreCase);
    public bool FromPuff => Source.Contains("Puffshroom", StringComparison.Ordinal);

    /// <summary>De slags wax, der findes i spillet.</summary>
    public static readonly string[] Waxes = ["Soft Wax", "Hard Wax", "Swirled Wax", "Caustic Wax"];
    /// <summary>Det andet, man kan få. Er listen på Macro-siden, og retter et enkelt fejllæst bogstav.</summary>
    public static readonly string[] Items = ["Treat", "Blueberry", "Strawberry", "Pineapple", "Sunflower Seed", "Bitterberry", "Neonberry", "Moon Charm", "Gumdrop", "Royal Jelly", "Star Jelly", "Glitter", "Glue", "Oil", "Enzyme",
        "Red Extract", "Blue Extract", "Tropical Drink", "Magic Bean", "Field Dice", "Smooth Dice", "Loaded Dice", "Purple Potion", "Super Smoothie", "Cloud Vial", "Micro-Converter", "Honeysuckle", "Whirligig", "Stinger", "Coconut",
        "Jelly Bean", "Ticket", "Ant Pass", "Robo Pass", "Festive Bean", "Spirit Petal", "Star Treat", "Atomic Treat", "Turpentine", "Box-O-Frogs", "Mythic Egg", "Diamond Egg", "Gold Egg", "Silver Egg", "Marshmallow Bee", "Snowflake", "Gingerbread Bear", "Night Bell",
        "Star Egg", "Present", "Red Drive", "Blue Drive", "White Drive", "Glitched Drive", "Comforting Vial", "Invigorating Vial", "Motivating Vial", "Refreshing Vial", "Satisfying Vial", "Paper Planter", "Ticket Planter", "Festive Planter"];
    private static readonly string[] Others = [.. Items, "Honey"];

    private static readonly Regex Shape = new(@"^\W{0,2}\+\s?(?<n>[\dlI|][\d.,\slI|]*?)\s+(?<item>[A-Za-z].*?)\s*(?:[\(\[{]\s*[ft]ro\w{1,2}\s+(?<from>[^\)\]}]+)(?<end>[\)\]}].*)?)?$", RegexOptions.CultureInvariant);

    /// <summary>Forstår teksten i en besked. null, når den ikke er noget at tælle.</summary>
    public static Gain? Parse(string text)
    {
        text = Regex.Replace(text, @"\s+", " ").Trim();
        var m = Shape.Match(text);
        // Et tal med store og små fejl må hellere læses igen end tælles forkert.
        if (m.Success && int.TryParse(Regex.Replace(m.Groups["n"].Value, @"[.,\s]", "").Replace('l', '1').Replace('I', '1').Replace('|', '1'), NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n > 0)
        {
            bool closed = m.Groups["from"].Success;
            string item = m.Groups["item"].Value;
            // Mangler slutningen, er bjælken halvt dækket, og så venter vi på en bedre aflæsning.
            if (!closed && item.IndexOfAny(['(', '[', '{']) >= 0) return null;
            // Mangler den sidste parentes, er navnet på stedet måske klippet over ("The Planter Of"). Så læses den igen.
            if (closed && !m.Groups["end"].Success && !Regex.IsMatch(m.Groups["from"].Value, @"[a-z][1IJl|]$")) return null;
            item = Tidy(item);
            // En ukendt slags wax skal have et rigtigt navn. Ellers er det to bjælker, der ligger oven på hinanden.
            if (Regex.IsMatch(item, @"\bwax", RegexOptions.IgnoreCase) && !Regex.IsMatch(item, @"^([A-Z][a-z]+ )+Wax$")) return null;
            if (item == "Debug Wax") return null; // kan ikke fås i spillet
            string from = closed ? Source0(m.Groups["from"].Value) : "";
            // Alle navne i spillet begynder med stort. Ellers er det læst forkert, og så læses det igen.
            return from.Length > 0 && !char.IsUpper(from[0]) && !char.IsDigit(from[0]) ? null : new Gain(item, n, from);
        }
        return Regex.IsMatch(text, @"\bwax(es)?\b", RegexOptions.IgnoreCase) && !text.Contains('+') ? new Gain(text, 0, "") : null;
    }

    private static string Tidy(string item)
    {
        item = item.Trim(' ', '.', ',', '-', '\'');
        string one = Single(item);
        if (Closest(one, Waxes, 2) is { } wax) return wax;
        if (Closest(one, ["Debug Wax"], 1) is { } none) return none;
        if (Closest(one, Others, one.Length >= 7 ? 2 : 1) is { } known) return known;
        return one;
    }

    private static string Source0(string from)
    {
        from = from.Trim();
        var words = from.Split(' ');
        for (int i = 0; i < words.Length; i++) {
            string w = words[i].ToLowerInvariant(); int far = Distance(w, "puffshroom");
            if (far <= 2 || (far <= 4 && w.Length >= 9 && Distance(w, "mushroom") > far)) return "Puffshroom";
        }
        return string.Join(' ', words);
    }

    /// <summary>Spillet skriver "1 Treat" og "2 Treats". Det er den samme ting.</summary>
    private static string Single(string s)
    {
        if (Regex.IsMatch(s, "wax[ec]s$", RegexOptions.IgnoreCase)) return s[..^2];
        if (s.EndsWith("oothies", StringComparison.Ordinal) || s.EndsWith("ookies", StringComparison.Ordinal)) return s[..^1];
        if (s.EndsWith("ies", StringComparison.Ordinal)) return s[..^3] + "y";
        return s.EndsWith('s') && !s.EndsWith("ss", StringComparison.Ordinal) && s != "Box-O-Frogs" ? s[..^1] : s;
    }

    private static string? Closest(string s, string[] all, int most)
    {
        var best = all.Select(a => (Name: a, Far: Distance(s.ToLowerInvariant(), a.ToLowerInvariant()))).MinBy(a => a.Far);
        return best.Far <= most ? best.Name : null;
    }

    internal static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++)
        {
            int corner = row[0]; row[0] = i;
            for (int j = 1; j <= b.Length; j++) { int up = row[j]; row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), corner + (a[i - 1] == b[j - 1] ? 0 : 1)); corner = up; }
        }
        return row[^1];
    }
}

/// <summary>
/// Følger hver besked, fra den kommer, til den er væk, så den kun tælles én gang. En ny besked kommer altid nederst med fuld farve.
/// Derefter kan den kun glide opad og blive svagere. Står der den samme tekst længere nede eller klarere end før, er det derfor en ny.
/// Får man mere af det samme lige efter, lægger spillet det sammen: "+1 Treat" bliver taget væk, og "+2 Treats" kommer nederst. Så er
/// der kun kommet én til. Den gamle forsvinder dér med fuld farve, og det gør en besked aldrig af sig selv.
/// </summary>
public sealed class MessageTracker
{
    private const double Forget = 12;
    /// <summary>Målt i spillets egne optagelser: en besked er på skærmen i 7,2 sekunder. Kommer der mere af det samme, mens den er under 5 sekunder gammel, lægges de sammen
    /// (set ved 4,9 og ikke ved 5,3). Lige omkring grænsen afgør det, om den gamle forsvandt, da den nye kom. Er de ikke lagt sammen, står den gamle der to sekunder endnu.</summary>
    private const double Merges = 4.85, Never = 5.5;
    /// <summary>Er den gamle gemt bag et vindue, bruges selve grænsen.</summary>
    private const double Unseen = 5.0;
    private const int MostReads = 8;
    /// <summary>Forsvinder en besked, der er klarere end det her, er det spillet, der har lagt den sammen med en ny.</summary>
    private const double Bright = 0.5;

    private sealed class Line
    {
        public required float[] Shape; public int Top; public double Alpha, Seen, Since, First, Sure, Checked;
        public bool Done, Counted, Hidden, Gone; public int Reads, Empty;
        /// <summary>Hvornår den første af de beskeder kom, som er lagt sammen til denne. Alle i samme kæde har det samme tal.</summary>
        public double Root = double.NaN;
        /// <summary>Læs den igen, for den har flyttet sig og kan være byttet ud med en, der næsten ligner ("+2" og "+3").</summary>
        public int Again; public Gain? Other; public int OtherVotes;
        public readonly Dictionary<Gain, int> Votes = [];
        public Gain? Best => Votes.Count == 0 ? null : Votes.MaxBy(v => v.Value).Key;
    }

    internal Action<string>? Trace;
    /// <summary>Hver tekst, der læses, også dem, der ikke er noget at tælle. Den samme besked kan komme flere gange.</summary>
    public Action<string>? Heard;
    private readonly MessageBars _bars = new();
    private readonly BarText _ocr = new();
    private readonly List<Line> _lines = [];
    private int _left, _right;
    private double _last = double.NegativeInfinity, _since = double.NegativeInfinity;
    /// <summary>Kan Windows læse tekst på denne pc?</summary>
    public bool Works => _ocr.Works;
    /// <summary>Hvor mange beskeder der står på skærmen lige nu, og hvor mange der er læst siden start.</summary>
    public int Showing { get; private set; }
    public int ReadCount { get; private set; }

    /// <param name="blocked">Ligger der noget oven på bjælken?</param>
    /// <returns>Det nye, der er set siden sidst.</returns>
    public List<Gain> Update(PixelImage img, double now, Func<Bar, bool>? blocked = null)
    {
        var news = new List<Gain>(); List<(Bar Bar, Gain? Text)>? texts = null;
        var bars = new List<(Bar Bar, float[] Shape, double Alpha)>(); var faint = new List<Bar>(); bool covered = false;
        foreach (var b in _bars.Find(img))
        {
            if (blocked?.Invoke(b) == true) { covered = true; continue; }
            if (!b.Even) { faint.Add(b); continue; }
            var (shape, alpha) = Look(img, b);
            if (alpha > 0.15) bars.Add((b, shape, alpha));
        }
        Showing = bars.Count + faint.Count;

        // En klar besked, der ikke er der mere, er taget væk af spillet og kommer ikke igen. Er noget dækket, eller har vi ikke kigget et stykke tid, ved vi det ikke.
        if (now - _last > 0.6) { _since = now; foreach (var l in _lines) l.Hidden = true; }
        _last = now;
        // Hvilke bjælker er de samme som før? Rækkefølgen kan ikke ændre sig.
        int n = _lines.Count, k = bars.Count; var best = new int[n + 1, k + 1];
        for (int i = n - 1; i >= 0; i--)
            for (int j = k - 1; j >= 0; j--)
            {
                best[i, j] = Math.Max(best[i + 1, j], best[i, j + 1]);
                if (Fits(_lines[i], bars[j], now) && Alike(_lines[i].Shape, bars[j].Shape)) best[i, j] = Math.Max(best[i, j], 1000 - Math.Min(500, Math.Abs(_lines[i].Top - bars[j].Bar.Top)) + best[i + 1, j + 1]);
            }
        var moves = new List<int>(); var now0 = new List<Line>(); var seen = new List<(Line Line, Bar Bar, bool Still)>();
        for (int i = 0, j = 0; i < n || j < k;)
        {
            if (i < n && j < k && Fits(_lines[i], bars[j], now) && Alike(_lines[i].Shape, bars[j].Shape) && best[i, j] == 1000 - Math.Min(500, Math.Abs(_lines[i].Top - bars[j].Bar.Top)) + best[i + 1, j + 1])
            {
                var l = _lines[i++]; var b = bars[j++]; bool still = Math.Abs(l.Top - b.Bar.Top) <= 1;
                moves.Add(b.Bar.Top - l.Top); Take(l, b); now0.Add(l); seen.Add((l, b.Bar, still));
            }
            else if (i < n && (j >= k || best[i + 1, j] >= best[i, j + 1])) now0.Add(_lines[i++]);
            else { var b = bars[j++]; var l = new Line { Shape = b.Shape, Top = b.Bar.Top, Alpha = b.Alpha, First = b.Alpha, Seen = now, Since = now }; now0.Add(l); seen.Add((l, b.Bar, false)); Trace?.Invoke($"{now:F1} ny y={b.Bar.Top} h={b.Bar.Height} a={b.Alpha:F2} len={b.Shape.Length}  kendte: " + string.Join(" ", _lines.Select(o => $"[{o.Best?.Amount} {o.Best?.Item} y={o.Top} a={o.Alpha:F2} len={o.Shape.Length} set={o.Seen:F1}]"))); }
        }
        _lines.Clear(); _lines.AddRange(now0);
        if (covered) _since = now;
        // De beskeder, der er gemt bag noget, glider med op som de andre. Så ved vi, hvornår de kommer frem igen.
        foreach (var l in _lines) if (l.Hidden && l.Seen < now) l.Top += moves.Count == 0 ? 0 : moves.Order().ElementAt(moves.Count / 2);
        // De svage bjælker på urolig bund viser kun, at en besked, vi kender, stadig er der. De har flyttet sig lige så langt som de andre.
        int move = moves.Count == 0 ? 0 : moves.Order().ElementAt(moves.Count / 2);
        foreach (var b in faint)
            if (_lines.Where(l => l.Seen < now && now - l.Seen <= 0.6 && (Math.Abs(b.Top - l.Top) <= 3 || Math.Abs(b.Top - l.Top - move) <= 5)).MinBy(l => Math.Abs(b.Top - l.Top - move)) is { } there) { there.Top = b.Top; there.Seen = now; there.Alpha = Math.Min(there.Alpha, 0.79); }
        // Er en besked begyndt at falme, kan spillet bagved ændre, hvordan teksten ser ud. Så kendes den på, hvor den er.
        foreach (var s in seen.Where(s => s.Line.Since == now && s.Line.First < 0.9).ToArray())
        {
            if (_lines.Where(l => l.Seen < now && now - l.Seen <= 0.6 && s.Line.Alpha <= l.Alpha + 0.2 && Faded(l, s.Line.Alpha, now) && (Math.Abs(s.Bar.Top - l.Top) <= 3 || Math.Abs(s.Bar.Top - l.Top - move) <= 5)).MinBy(l => Math.Abs(s.Bar.Top - l.Top - move)) is { } old)
            { old.Top = s.Bar.Top; old.Seen = now; old.Alpha = Math.Min(old.Alpha, s.Line.Alpha); _lines.Remove(s.Line); seen.Remove(s); }
            // En ny besked er helt klar, når den kommer. Har vi kigget hele tiden, er det her en gammel.
            else if (now - _since > 8 && s.Line.First < 0.75) s.Line.Done = true;
        }
        // Er noget dækket, ved vi ikke, om de andre er taget væk eller bare gemt.
        if (!covered && blocked is not null && bars.Count + faint.Count > 0) covered = _lines.Any(l => l.Seen < now && now - l.Seen < 0.6 && !l.Hidden && blocked(new Bar(bars.Count > 0 ? bars[0].Bar.Left : faint[0].Left, l.Top, bars.Count > 0 ? bars[0].Bar.Right : faint[0].Right, l.Top + 20, 0)));
        // Kun dem, der står bag det, der dækker, er gemt. Resten er væk, og så er de lagt sammen med en ny.
        if (bars.Count + faint.Count > 0) (_left, _right) = bars.Count > 0 ? (bars[0].Bar.Left, bars[0].Bar.Right) : (faint[0].Left, faint[0].Right);
        if (covered) foreach (var l in _lines) if (l.Seen < now && now - l.Seen < 0.6 && !l.Hidden && (blocked is null || _right == 0 || blocked(new Bar(_left, l.Top - 14, _right, l.Top + 34, 0)))) l.Hidden = true;

        // Læs. Det nyeste først, og kun et par stykker ad gangen, så pc'en ikke arbejder for hårdt.
        int budget = 4;
        foreach (var (l, bar, still) in seen.OrderBy(s => s.Line.Reads).ThenByDescending(s => s.Bar.Top))
        {
            if (budget == 0 || l.Alpha < 0.3) continue;
            // Alt andet end honning læses igen to gange i sekundet, så længe det kan ses.
            if (l.Counted && l.Again == 0 && now - l.Checked > 0.5 && l.Best!.Item != "Honey") l.Again = 1;
            if (l.Done) { if (l.Again > 0 && l.Counted && still) { budget--; l.Again--; l.Checked = now; Check(l, Gain.Parse(_ocr.Read(img, bar, l.Again % 2 == 0 ? 3 : 4))); } continue; }
            budget--; string text = _ocr.Read(img, bar, l.Reads % 2 == 0 ? 3 : 4); l.Reads++; Heard?.Invoke(text);
            if (l.Reads == 1) ReadCount++;
            if (Gain.Parse(text) is { } gain)
            {
                // Er det en, vi allerede kender, som bare så anderledes ud et øjeblik (en anden bjælke gled hen over)? En ny kommer altid nederst.
                if (l.Votes.Count == 0 && _lines.FirstOrDefault(o => o != l && !seen.Any(s => s.Line == o) && Same(o.Best, gain) && (Fits(o, (bar, l.Shape, l.Alpha), now) || l.First < 0.75 || (Under(l) && now - o.Since < 8) || (now - o.Seen <= 3 && o.Alpha >= 0.8 && bar.Top < _lines.Max(x => x.Top) - 62))) is { } old)
                {
                    _lines.Remove(old); l.Done = old.Done; l.Counted = old.Counted; l.Root = old.Root; l.Reads += old.Reads; foreach (var v in old.Votes) l.Votes[v.Key] = v.Value; l.Since = old.Since;
                    if (l.Done) continue;
                }
                l.Votes[gain] = l.Votes.GetValueOrDefault(gain) + (still ? 2 : 1);
                var order = l.Votes.Values.OrderDescending().ToArray();
                if (now - l.Since >= 0.5 && order[0] >= 3 && (order.Length == 1 || order[0] - order[1] >= 2)) Count(l);
            }
            else if (++l.Empty >= 4 && l.Votes.Count == 0) l.Done = true; // en besked om noget andet
            if (l.Reads >= MostReads && !l.Done && now - l.Since >= 0.5) { if (l.Best is not null) Count(l); else l.Done = true; }
        }

        // Forsvandt den, før den var læst nok? En klar besked forsvinder kun, når den bliver lagt sammen med en ny, og så tælles den med dér.
        // Blev den dækket, eller fik den lov at falme, er det bedste bud bedre end ingenting.
        foreach (var l in _lines.ToArray())
        {
            if (!l.Done && now - l.Seen > 1.5 && l.Best is not null && (l.Hidden || l.Alpha < 0.8 || l.Votes.Values.Sum() >= 3)) Count(l);
            if (now - l.Seen > Forget) _lines.Remove(l);
        }
        return news;

        // Alt, der står på skærmen lige nu.
        List<(Bar Bar, Gain? Text)> Texts() => texts ??= [.. bars.Select(b => b.Bar).Concat(faint).Select(b => (b, Gain.Parse(_ocr.Read(img, b)) ?? Gain.Parse(_ocr.Read(img, b, 4))))];
        void Count(Line l)
        {
            l.Done = l.Counted = true; l.Again = 2; var g = l.Best!;
            // En ny besked kommer nederst med fuld farve. Er den svagere, eller mangler stedet, og stod der lige før den samme ting i samme antal på pladsen, er det den, bare læst forkert.
            if (g.Amount > 0 && (l.First < 0.97 || g.Source.Length == 0) && _lines.FirstOrDefault(o => o != l && o.Counted && o.Since < l.Since && o.Best!.Item == g.Item && o.Best.Amount == g.Amount && l.Since - o.Seen < 1.5 && Math.Abs(o.Top - l.Top) <= 40) is { } twin && Texts().Count(t => t.Text is { } x && x.Item == g.Item && x.Amount == g.Amount) < 2)
            { l.Votes.Clear(); l.Votes[twin.Best!] = 3; l.Root = twin.Root; l.Since = twin.Since; return; }
            // Er en senere besked i samme kæde allerede talt, er den her talt med i den.
            if (g.Amount > 0 && l.Seen < now && _lines.Any(o => o != l && o.Counted && o.Since > l.Since && o.Root <= l.Since && Key(o.Best, g) && o.Best!.Amount > g.Amount)) { l.Root = l.Since; return; }
            int before = g.Amount == 0 ? 0 : Before(l); if (g.Amount == 0 || g.Amount > before) news.Add(g with { Amount = g.Amount - before });
        }
        // Står der et højere tal end det, der er talt, er det en ny besked på den gamles plads. Tre aflæsninger skal være enige.
        void Check(Line l, Gain? g)
        {
            var b = l.Best!; if (g is null || !Key(b, g) || g.Amount <= b.Amount || b.Amount == 0) { if (g == b) l.OtherVotes = 0; return; }
            l.OtherVotes = g == l.Other ? l.OtherVotes + 1 : 1; l.Other = g;
            if (l.OtherVotes < 3) { l.Again = Math.Max(l.Again, 1); return; }
            news.Add(g with { Amount = g.Amount - b.Amount }); l.Votes.Clear(); l.Votes[g] = 3; l.OtherVotes = 0; l.Again = 0; l.Since = now;
        }
        // Så meget af tallet er allerede talt i den besked, der blev lagt sammen med denne.
        int Before(Line l)
        {
            var g = l.Best!; l.Root = l.Since;
            var old = _lines.Where(o => o != l && o.Best is { } b && Key(b, g) && b.Amount > 0 && b.Amount < g.Amount && o.Since < l.Since && (l.Since - o.Since) is var age && (Grew(o, l, age) || (age < Merges && o.First >= 0.85) || (o.Alpha >= Bright - 0.15 && (age < Merges || (o.Hidden ? age < Unseen : age < Never && o.Seen > l.Since - 0.6 && o.Seen < l.Since + 0.2 && Room(o, l))) && !There(o, l)))).MaxBy(o => o.Since);
            if (old is null) return 0;
            // Spillet har taget den gamle væk, så ingen bjælke kan være den igen.
            if (!old.Hidden && old.Seen < l.Since + 0.2) old.Gone = true;
            int done;
            if (old.Counted) { done = old.Best!.Amount; if (double.IsNaN(old.Root)) old.Root = old.Since; }
            else { old.Done = true; done = Before(old); }
            l.Root = old.Root;
            // Det højeste, der er talt i kæden. Den nærmeste kan være sprunget over, fordi der kom mange lige efter hinanden.
            return Math.Max(done, _lines.Where(o => o != l && o.Counted && o.Root == l.Root && Key(o.Best, g) && o.Best!.Amount < g.Amount).Select(o => o.Best!.Amount).DefaultIfEmpty(0).Max());
        }
        // En lang kæde, fx "+14 Blueberries" og så "+22". Kommer der to lige efter hinanden, når den midterste aldrig at blive læst, og så ser springet ud til at være for gammelt.
        // Er det nye tal kun lidt højere, og er det gamle væk fra skærmen, er det den samme kæde.
        bool Grew(Line o, Line l, double age) => age is >= Merges and < 6 && o.Root < o.Since - 0.01 && o.Best!.Amount >= 5 && l.Best!.Amount <= 2 * o.Best.Amount && !Texts().Any(t => t.Text is { } x && x.Item == o.Best.Item && x.Amount == o.Best.Amount);
        // Var der plads til den gamle, da de nye skubbede den op? Ellers er den bare gledet ud over toppen og ikke lagt sammen med nogen.
        bool Room(Line o, Line l) => o.Top - 31 * _lines.Count(x => x.Since > o.Seen && x.Since <= l.Since && x.First >= 0.85) > 30;
        // Nye beskeder kommer altid nederst. Står der en ældre under den her, er den ikke ny.
        bool Under(Line l) => _lines.Any(o => o != l && o.Seen == now && o.Top > l.Top + 8 && o.Since < l.Since);
        // Står den gamle besked stadig på skærmen ved siden af den nye? Så er de ikke lagt sammen, og begge tæller.
        bool There(Line o, Line l)
        {
            if (o.Sure > l.Since + 0.2) return true;
            Texts();
            Trace?.Invoke($"{now:F1} er [{o.Best}] der endnu? set {o.Seen:F1} a={o.Alpha:F2} y={o.Top}: " + string.Join(" ", texts!.Select(t => $"({t.Bar.Top}{(t.Bar.Even ? "" : "~")} {t.Text?.Amount} {t.Text?.Item} {t.Text?.Source})")));
            // Kan bjælken ikke læses, men er den på den gamles plads, er det den.
            return texts!.Any(t => Math.Abs(t.Bar.Top - l.Top) > 3 && (t.Text is { Source.Length: > 0 } x ? Same(o.Best, x) : o.Seen > l.Since + 0.2 && Math.Abs(t.Bar.Top - o.Top) <= 3));
        }
        void Take(Line l, (Bar Bar, float[] Shape, double Alpha) b)
        {
            if (Math.Abs(l.Top - b.Bar.Top) > 3) l.Again = Math.Max(l.Again, 2);
            l.Top = b.Bar.Top; l.Alpha = Math.Min(l.Alpha + 0.05, b.Alpha); l.Seen = l.Sure = now; l.Hidden = false;
            if (b.Alpha > 0.5) l.Shape = b.Shape;
        }
    }

    /// <summary>Kan bjælken være den samme besked? Den kan kun være gledet op (den fjedrer op til 16 pixels tilbage, og der er 31 til den næste) og være blevet svagere.</summary>
    private static bool Fits(Line l, (Bar Bar, float[] Shape, double Alpha) b, double now) => !l.Gone && (l.Hidden || l.Alpha < 0.8 || now - l.Seen <= 1) && b.Bar.Top <= l.Top + 22 && b.Alpha <= l.Alpha + (now - l.Seen <= 1 ? 0.22 : 0.2);

    /// <summary>En besked er mindst fire sekunder om at falme. Er den pludselig meget svagere end lige før, er det en anden.</summary>
    private static bool Faded(Line l, double alpha, double now) => l.Alpha - alpha <= 0.3 + 0.3 * (now - l.Seen);

    /// <summary>Den samme besked, også når navnet på den, det kom fra, blev læst lidt forkert den ene gang.</summary>
    private static bool Same(Gain? a, Gain b) => a is not null && a.Item == b.Item && a.Amount == b.Amount && (a.Source == b.Source || a.Source.Length == 0 || b.Source.Length == 0 || Gain.Distance(a.Source, b.Source) <= 4);

    /// <summary>Den samme ting fra det samme sted, også når et enkelt bogstav i stedet er læst forkert.</summary>
    private static bool Key(Gain? a, Gain b) => a is not null && a.Item == b.Item && (a.Source == b.Source || (a.Source.Length >= 5 && b.Source.Length >= 5 && Gain.Distance(a.Source, b.Source) <= (b.Source.Length >= 9 ? 2 : 1)));

    /// <summary>Hvor meget skrift der er i hver kolonne, og hvor klar bjælken er fra 0 til 1.</summary>
    private static (float[] Shape, double Alpha) Look(PixelImage img, Bar b)
    {
        int w = b.Right - b.Left; var sum = new float[w]; var count = new int[256];
        int low = Math.Min((b.Color >> 16) & 255, Math.Min((b.Color >> 8) & 255, b.Color & 255));
        for (int y = b.Top + 1; y < b.Bottom - 1; y++)
            for (int x = 0; x < w; x++) { var p = img[b.Left + x, y]; int v = Math.Max(0, Math.Min(p.R, Math.Min(p.G, p.B)) - low); sum[x] += v < 24 ? 0 : v; count[v]++; }
        int peak = 255; for (int c = count[255]; c < 30 && peak > 0;) c += count[--peak];
        // Kun fra det første til det sidste bogstav, så det er lige meget, om bjælken er ved at glide ind fra siden.
        int from = Array.FindIndex(sum, v => v > 60), to = Array.FindLastIndex(sum, v => v > 60); if (from < 0) return ([], 0);
        var shape = sum[from..(to + 1)]; for (int x = 0; x < shape.Length; x++) shape[x] /= Math.Max(peak, 1);
        return (shape, Math.Min(1, peak / 215.0));
    }

    private static bool Alike(float[] a, float[] b)
    {
        if (Math.Abs(a.Length - b.Length) > 2) return false;
        for (int move = -1; move <= 1; move++) if (Same(a, b, move)) return true;
        return false;

        static bool Same(float[] a, float[] b, int move)
        {
            float run = 0; const int wide = 5; float Off(int x) => x < 0 ? 0 : Math.Abs((x < a.Length ? a[x] : 0) - (x + move >= 0 && x + move < b.Length ? b[x + move] : 0));
            for (int x = 0; x < Math.Max(a.Length, b.Length); x++) if ((run += Off(x) - Off(x - wide)) > 9) return false;
            return true;
        }
    }
}
/// <summary>Én linje i loggen.</summary>
public sealed record LootEntry(DateTime When, string Item, int Amount, string Source);

/// <summary>Alt, man har fået, siden man sidst begyndte forfra: enten wax (og andet fra Puffshrooms) eller alle ting til Macro-siden. Hver ligger i sin egen lille fil.</summary>
public sealed class LootLog
{
    public const int MaxRecent = 60;
    public sealed class Data
    {
        public DateTime Since { get; set; } = DateTime.Now;
        /// <summary>Så længe har BSS Boost Overlay læst beskeder, i sekunder.</summary>
        public double Watched { get; set; }
        public Dictionary<string, long> Waxes { get; set; } = [];
        public Dictionary<string, long> PuffWaxes { get; set; } = [];
        public Dictionary<string, long> Others { get; set; } = [];
        public List<LootEntry> Recent { get; set; } = [];

        /// <summary>De kendte waxes, også dem man ikke har fået endnu, og derefter nye slags.</summary>
        public List<(string Name, long Count)> AllWaxes() => [.. Gain.Waxes.Concat(Waxes.Keys.Except(Gain.Waxes).Order(StringComparer.Ordinal)).Select(w => (w, Waxes.GetValueOrDefault(w)))];
        /// <summary>De valgte ting i samme rækkefølge som i menuen.</summary>
        public List<(string Name, long Count)> Tracked(ICollection<string> picked) => [.. Gain.Waxes.Concat(Gain.Items).Where(picked.Contains).Concat(picked.Except(Gain.Waxes).Except(Gain.Items).Order(StringComparer.Ordinal)).Select(i => (i, Others.GetValueOrDefault(i)))];
        /// <summary>Pr. time, når der er talt i mindst fem minutter.</summary>
    }

    public static string Text(long n) => n.ToString("N0", CultureInfo.InvariantCulture);
    private readonly bool _everything;
    /// <summary>Hvor længe der er talt, i hele ti sekunder.</summary>
    public long Tens { get { lock (_lock) return (long)(_data.Watched / 10); } }

    private readonly object _lock = new();
    private readonly string? _path;
    private Data _data = new();
    private int _version;
    private double _savedAt;
    /// <summary>Skifter, hver gang der er noget nyt at vise.</summary>
    public int Version { get { lock (_lock) return _version; } }

    /// <param name="everything">Sandt: tæl alle ting, uanset hvor de kommer fra. Falsk: kun wax og ting fra Puffshrooms.</param>
    public LootLog(string? path = null, bool everything = false)
    {
        _everything = everything; _path = path ?? (Settings.TestMode ? null : Path.Combine(Path.GetDirectoryName(Settings.FilePath)!, everything ? "resources.json" : "waxes.json"));
        try
        {
            if (!File.Exists(_path)) return;
            var d = JsonSerializer.Deserialize<Data>(File.ReadAllText(_path)) ?? new Data();
            d.Waxes ??= []; d.PuffWaxes ??= []; d.Others ??= []; d.Recent = [.. (d.Recent ?? []).Where(r => r?.Item is not null).Take(MaxRecent)]; _data = d;
            d.Waxes.Remove("Debug Wax"); d.PuffWaxes.Remove("Debug Wax");
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            // En ødelagt fil gemmes ved siden af, så tallene måske kan reddes.
            try { if (e is JsonException) File.Copy(_path!, _path + ".unreadable", true); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>Lægger det til, der er værd at huske: al wax, hvor end den kommer fra, og alt andet end honning fra Puffshrooms.</summary>
    public bool Add(Gain g)
    {
        if (_everything ? g.Amount <= 0 || !g.IsThing : !g.IsWax && (!g.FromPuff || g.Item == "Honey")) return false;
        lock (_lock)
        {
            if (g.Amount > 0)
            {
                if (g.IsWax && !_everything) { Plus(_data.Waxes); if (g.FromPuff) Plus(_data.PuffWaxes); } else Plus(_data.Others);
            }
            _data.Recent.Insert(0, new LootEntry(DateTime.Now, g.Item, g.Amount, g.Source));
            if (_data.Recent.Count > MaxRecent) _data.Recent.RemoveRange(MaxRecent, _data.Recent.Count - MaxRecent);
            _version++; Save();
        }
        return true;
        void Plus(Dictionary<string, long> all) => all[g.Item] = all.GetValueOrDefault(g.Item) + g.Amount;
    }

    /// <summary>Tæller tiden, mens der bliver læst, så "pr. time" ikke bliver forkert af, at spillet var lukket.</summary>
    public void Watch(double seconds)
    {
        lock (_lock) { _data.Watched += seconds; _savedAt += seconds; if (_savedAt > 60) Save(); }
    }

    public Data Now()
    {
        lock (_lock) return new Data { Since = _data.Since, Watched = _data.Watched, Waxes = new(_data.Waxes), PuffWaxes = new(_data.PuffWaxes), Others = new(_data.Others), Recent = [.. _data.Recent] };
    }

    public void Clear() { lock (_lock) { _data = new Data(); _version++; Save(); } }
    public void Flush() { lock (_lock) if (_savedAt > 0) Save(); }

    private void Save()
    {
        _savedAt = 0; if (_path is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path + ".new", JsonSerializer.Serialize(_data)); File.Move(_path + ".new", _path, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // så prøves der igen næste gang
    }
}
