using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using D = System.Drawing;

namespace BssOverlay;

/// <summary>
/// Boksen øverst på skærmen, når man står ved en dispenser. Er den klar, er boksen blå og har tasten "E" foran: "Check inside the Stockings".
/// Er den brugt, er boksen rød, og spillet skriver selv, hvor lang tid der er igen: "Check inside the Stockings (59:56)".
/// Den tid er den helt rigtige, så den bruges frem for ventetiden fra wikien.
/// </summary>
public sealed class PromptBox
{
    // Målt på rigtige billeder: boksen er altid lige stor og står midt for, 65 pixels fra toppen.
    private const int Wide = 360, From = 60, High = 64, Key = 76;

    /// <param name="Ready">Boksen er blå, så den kan tages nu.</param>
    /// <param name="Seconds">Tiden i den røde boks.</param>
    public sealed record Seen(TimerDef Def, bool Ready, double? Seconds);

    public static D.Rectangle Area(int width) => new(width / 2 - Wide / 2, From, Wide, High);

    private readonly BarText _ocr = new();
    private ulong _mask; private int _looks; private Seen? _known; private double _readAt = double.NegativeInfinity;
    /// <summary>Det, der sidst blev læst. Til test.</summary>
    internal string Text { get; private set; } = "";
    /// <summary>Alle forsøg på den samme boks. Til test.</summary>
    internal List<string> Tried { get; } = [];

    private const int Ways = 4;
    private enum Look0 { None, Ready, Waiting }

    /// <summary>Tiden står for sig selv efter det sidste mellemrum, så den kan læses uden resten.</summary>
    private static List<Bar> Apart(PixelImage img, Bar line)
    {
        int gap = 0, last = -1, seen = -1;
        for (int x = line.Left; x < line.Right; x++)
        {
            bool ink = false; for (int y = line.Top; y < line.Bottom && !ink; y++) { var p = img[x, y]; ink = Math.Min(p.R, Math.Min(p.G, p.B)) > 190; }
            if (!ink) { gap++; continue; }
            if (seen >= 0 && gap >= 5) last = x - gap / 2;
            seen = x; gap = 0;
        }
        return last < 0 ? [line] : [line with { Right = last }, line with { Left = last }];
    }

    /// <summary>
    /// Uret i enden af linjen, "(3:59:58)". Windows er god til cifrene, men taber kolon, og nogle gange ser den slet ikke noget, der står i parentes.
    /// Så her findes hvert tegn for sig: kolonerne kendes på formen, og kun cifrene bliver læst.
    /// </summary>
    private double? Clock(PixelImage img, Bar line)
    {
        bool Ink(int x, int y) { var p = img[x, y]; return Math.Min(p.R, Math.Min(p.G, p.B)) > 178; }
        // Tegnene fra højre mod venstre, til der kommer et mellemrum.
        var marks = new List<(int From, int To, int Ink, int Top, int Bottom)>(); int end = -1, gap = 0;
        for (int x = line.Right - 5; x >= line.Left - 1; x--)
        {
            bool any = false; if (x >= line.Left) for (int y = line.Top; y < line.Bottom && !any; y++) any = Ink(x, y);
            if (any) { if (end < 0) end = x; gap = 0; continue; }
            if (end >= 0) { int ink = 0, top = 99, bottom = 0; for (int i = x + 1; i <= end; i++) for (int y = line.Top; y < line.Bottom; y++) if (Ink(i, y)) { ink++; top = Math.Min(top, y); bottom = Math.Max(bottom, y); } marks.Insert(0, (x + 1, end, ink, top, bottom)); end = -1; }
            if (marks.Count > 0 && ++gap >= 5) break;
        }
        if (marks.Count is < 5 or > 10) return null;
        var inside = marks[1..^1]; string shape = string.Concat(inside.Select(m => IsColon(m) ? ':' : '0')); int digits = shape.Count(c => c == '0');
        if (!Regex.IsMatch(shape, "^0{1,2}(:00){1,2}$")) return null;
        var votes = new Dictionary<string, int>(); var part = new Bar(inside[0].From - 1, line.Top, inside[^1].To + 2, line.Bottom, line.Color);
        foreach (int scale in new[] { 2, 4, 3, 5 })
        {
            string t = Regex.Replace(_ocr.Read(img, part, scale, 130).Replace('O', '0').Replace('o', '0').Replace('l', '1').Replace('I', '1').Replace('|', '1').Replace('S', '5').Replace('B', '8'), @"\D", "");
            if (t.Length == digits && (votes[t] = votes.GetValueOrDefault(t) + 1) == 2) break;
        }
        if (votes.Count == 0) return null;
        string best = votes.MaxBy(v => v.Value).Key; int n = 0; return Seconds("(" + string.Concat(shape.Select(c => c == ':' ? ':' : best[n++])) + ")");

        // To små prikker over hinanden med luft imellem.
        bool IsColon((int From, int To, int Ink, int Top, int Bottom) m)
        {
            if (m.To - m.From > 4) return false;
            for (int y = m.Top; y <= m.Bottom; y++) { bool any = false; for (int x = m.From; x <= m.To && !any; x++) any = Ink(x, y); if (!any) return true; }
            return false;
        }
    }

    /// <summary>De vandrette linjer med skrift i boksen.</summary>
    private static List<Bar> Lines(PixelImage img, Bar all)
    {
        var lines = new List<Bar>(); int start = -1;
        for (int y = all.Top; y <= all.Bottom; y++)
        {
            int ink = 0; if (y < all.Bottom) for (int x = all.Left + 4; x < all.Right - 4; x++) { var p = img[x, y]; if (Math.Min(p.R, Math.Min(p.G, p.B)) > 200) ink++; }
            if (ink > 2) { if (start < 0) start = y; } else if (start >= 0) { if (y - start >= 8) lines.Add(all with { Top = Math.Max(all.Top, start - 3), Bottom = Math.Min(all.Bottom, y + 3) }); start = -1; }
        }
        return lines;
    }

    /// <summary>Hvad står der i boksen? null, når der ikke er nogen boks, eller den handler om noget andet.</summary>
    /// <param name="img">Udsnittet fra <see cref="Area"/>.</param>
    public Seen? Look(PixelImage img, double now)
    {
        var (kind, color) = Kind(img); if (kind == Look0.None) { _mask = 0; _known = null; _looks = 0; return null; }
        // Teksten læses kun, når den ser anderledes ud, og et par gange til for en sikkerheds skyld. Uret i den røde boks skifter hvert sekund.
        ulong mask = Ink(img, kind); bool same = mask == _mask; if (!same) { _mask = mask; _looks = 0; }
        if (_looks >= Ways || (!same && now - _readAt < 0.15 && _known is not null)) return _known;
        _readAt = now; int left = kind == Look0.Ready ? Key : 8; var all = new Bar(left, 4, Wide - 9, High - 4, color);
        // Windows springer somme tider den sidste linje over, og det er dér, tiden står. Så læses linjerne hver for sig.
        for (; _looks < Ways;)
        {
            int way = _looks++; Text = way is 0 or 3 ? _ocr.Read(img, all, way == 0 ? 3 : 2, way == 0 ? 130 : 0) : string.Join(" ", Lines(img, all).SelectMany(l => way == 2 ? Apart(img, l) : [l]).Select(l => _ocr.Read(img, l, 3, 130))); if (Settings.TestMode) Tried.Add(Text);
            if (Parse(Text, kind == Look0.Ready) is { } hit)
            {
                // Uret, hvor hvert tegn er fundet for sig, er mere sikkert end hele teksten på én gang.
                if (!hit.Ready && Lines(img, all) is { Count: > 0 } l0 && Clock(img, l0[^1]) is { } sure) hit = hit with { Seconds = sure };
                _looks = Ways; return _known = hit;
            }
            // Handler den slet ikke om en dispenser, er der ingen grund til at prøve igen med det samme.
            if (TimerBoard.InPrompt(Regex.Replace(Text, @"[\(\[{].*$", "")) is not { } def) break;
            if (kind == Look0.Waiting && Lines(img, all) is { Count: > 0 } lines && Clock(img, lines[^1]) is { } time) { _looks = Ways; if (Settings.TestMode) Text += $" [{time}]"; return _known = new Seen(def, false, time); }
        }
        return _known = same ? _known : null;
    }

    /// <summary>Forstår teksten: hvilken dispenser, og hvor længe der er igen.</summary>
    internal static Seen? Parse(string text, bool ready)
    {
        text = Regex.Replace(text, @"\s+", " ").Trim(); double? left = Seconds(text);
        // En blå boks har aldrig en tid, og en rød har altid. Passer det ikke, er det læst forkert.
        if (ready == left is not null) return null;
        string name = Regex.Replace(text, @"[\(\[{].*$", ""); return TimerBoard.InPrompt(name) is { } def ? new Seen(def, ready, left) : null;
    }

    /// <summary>"(59:56)", "(3:59:12)", "(21h 40m)" eller "(45s)" i sekunder.</summary>
    internal static double? Seconds(string text)
    {
        // Windows læser nogle gange kolon som punktum og nul som O.
        var m = Regex.Match(text, @"[\(\[{]\s*(?<t>[\dOolI|:;.,•·\shmsd]+?)\s*[\)\]}]?\s*$"); if (!m.Success) return null;
        string t = m.Groups["t"].Value.Replace('O', '0').Replace('o', '0').Replace('l', '1').Replace('I', '1').Replace('|', '1');
        if (Regex.IsMatch(t, "[hmsd]"))
        {
            double sum = 0; bool any = false; foreach (Match p in Regex.Matches(t, @"(\d+)\s*([dhms])")) { any = true; sum += int.Parse(p.Groups[1].Value, CultureInfo.InvariantCulture) * p.Groups[2].Value switch { "d" => 86400, "h" => 3600, "m" => 60, _ => 1 }; }
            return any && sum <= 172800 ? sum : null;
        }
        var parts = Regex.Split(t.Trim(), @"\s*[:;.,•·]+\s*"); if (parts.Length is < 2 or > 3 || parts.Any(p => !Regex.IsMatch(p, @"^\d{1,2}$"))) return null;
        var n = parts.Select(p => int.Parse(p, CultureInfo.InvariantCulture)).ToArray(); if (n[1..].Any(v => v > 59)) return null;
        return n.Aggregate(0, (sum, v) => sum * 60 + v);
    }

    private static (Look0, int Color) Kind(PixelImage img)
    {
        if (img.Width < Wide || img.Height < High) return (Look0.None, 0);
        int red = 0, blue = 0, n = 0; List<int> reds = [], blues = [];
        for (int y = 10; y < 48; y += 2)
            for (int x = Key + 4; x < Wide - 20; x += 3)
            {
                var p = img[x, y]; n++; int c = p.R << 16 | p.G << 8 | p.B;
                if (p.R > 90 && p.R - p.G > 50 && p.R - p.B > 45) { red++; reds.Add(c); } else if (p.B > 95 && p.B - p.R > 50 && p.B - p.G > 25) { blue++; blues.Add(c); }
            }
        if (red > n * 0.45) return (Look0.Waiting, Middle(reds));
        if (blue < n * 0.45) return (Look0.None, 0);
        // Foran den blå boks står tasten på en næsten hvid firkant. Uden den er det bare himmel.
        int key = 0, spots = 0; for (int y = 10; y < 46; y += 2) for (int x = 14; x < 60; x += 2) { var p = img[x, y]; spots++; if (Math.Min(p.R, Math.Min(p.G, p.B)) > 190) key++; }
        return key > spots * 0.55 ? (Look0.Ready, Middle(blues)) : (Look0.None, 0);

        static int Middle(List<int> c) { int Part(int shift) => c.Select(v => (v >> shift) & 255).Order().ElementAt(c.Count / 2); return Part(16) << 16 | Part(8) << 8 | Part(0); }
    }

    /// <summary>Et tal for, hvor bogstaverne er, så vi kan se, om teksten har ændret sig.</summary>
    private static ulong Ink(PixelImage img, Look0 kind)
    {
        ulong hash = 14695981039346656037; int ink = 0;
        for (int y = 4; y < High - 4; y++)
            for (int x = kind == Look0.Ready ? Key : 8; x < Wide - 9; x++)
            {
                var p = img[x, y]; if (Math.Min(p.R, Math.Min(p.G, p.B)) < 205) continue;
                ink++; hash = (hash ^ (ulong)(y * Wide + x)) * 1099511628211;
            }
        return ink == 0 ? 0 : hash;
    }

    /// <summary>
    /// Er E blevet trykket (eller boksen klikket på), siden vi spurgte sidst? Der spørges kun om den ene tast, og kun mens en dispensers blå boks er på skærmen.
    /// Løber man væk med det samme, når den røde boks ikke at komme frem, og så er det her det eneste tegn på, at den blev taget.
    /// </summary>
    internal static bool Taken(D.Rectangle box)
    {
        bool key = (GetAsyncKeyState(0x45) & 0x8001) != 0, click = (GetAsyncKeyState(1) & 0x8001) != 0;
        return key || (click && GetCursorPos(out var at) && box.Contains(at.X, at.Y));
    }

    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
}

/// <summary>Følger boksen fra den kommer, til den er væk, og retter timerne efter den.</summary>
public sealed class PromptWatch(TimerBoard board)
{
    private (TimerDef Def, double Seconds, double At)? _red;
    private TimerDef? _blue; private double _takenAt = double.NegativeInfinity;
    /// <summary>Efter et tryk på E kan boksen stadig være blå et øjeblik.</summary>
    private const double Changing = 4;

    /// <param name="taken">Er E trykket siden sidst? Kaldes kun, når boksen er blå og handler om en dispenser.</param>
    public void Update(PromptBox.Seen? seen, Func<bool> taken, double now)
    {
        if (seen is null) { _blue = null; _red = null; return; }
        if (!seen.Ready)
        {
            // Passer tiden med vores egen, eller kender vi den ikke, bruges den med det samme. Ellers skal to aflæsninger i træk være enige, så et enkelt forkert ciffer ikke ødelægger timeren.
            double left = seen.Seconds!.Value; bool near = board.Left(seen.Def) is not { } mine || Math.Abs(mine - left) < 45, again = _red is { } r && r.Def == seen.Def && now - r.At > 0.5 && Math.Abs(r.Seconds - (now - r.At) - left) <= 2;
            if (near || again) board.Sync(seen.Def, left);
            // Den samme aflæsning huskes, til den er skiftet, så den ikke bekræfter sig selv.
            if (_red is not { } old || old.Def != seen.Def || old.Seconds != left) _red = (seen.Def, left, now);
            _blue = null; return;
        }
        _red = null;
        // Et tryk fra før boksen kom, tæller ikke.
        if (_blue != seen.Def) { _blue = seen.Def; _ = taken(); if (now - _takenAt > Changing) board.Sync(seen.Def, 0); return; }
        if (taken()) { _takenAt = now; board.Start(seen.Def); }
        else if (now - _takenAt > Changing) board.Sync(seen.Def, 0); // stadig blå: så blev den ikke taget
    }
}
