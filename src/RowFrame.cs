using System;
using System.Collections.Generic;
using System.Linq;
using D = System.Drawing;

namespace BssOverlay;

/// <summary>
/// Finder buff-rækken på dens form og ikke på, hvad der er i den: felter på 38×38 pixels, der står kant mod kant fra venstre side.
/// Så sidder rækken rigtigt, også når ingen af de buffs, BSS Boost Overlay kender, er i gang.
/// </summary>
public static class RowFrame
{
    private const int Size = BuffTemplate.Size, Most = 50; // hele bredden på en skærm med 1920. Under et stort boost kan der være over 40

    /// <param name="Y">Øverste kant.</param>
    /// <param name="Count">Pladser fra venstre til og med det sidste ikon.</param>
    /// <param name="Sure">Så mange af dem har både over- og underkant lige nu. Et ikon, der hopper i størrelse, har ikke.</param>
    public readonly record struct Row(int Y, int Count, int Sure);

    public static Row At(PixelImage img, int y)
    {
        int count = 0, sure = 0, missing = 0, slots = Math.Min(Most, img.Width / Size);
        if (y < 1 || y + Size >= img.Height) return new(y, 0, 0);
        for (int k = 0; k < slots && missing < 3; k++)
            if (Has(img, k, y)) { sure++; count = k + 1; missing = 0; } else missing++;
        return new(y, count, sure);
    }

    public static Row Best(PixelImage img, int from, int to)
    {
        var best = new Row(from, 0, 0);
        for (int y = from; y <= to; y++) if (At(img, y) is var r && r.Sure > best.Sure) best = r;
        return best;
    }

    /// <summary>Er der et ikon i normal størrelse på plads nummer k?</summary>
    public static bool Has(PixelImage img, int k, int y) => Edge(img, k * Size, y - 1) && Edge(img, k * Size, y + Size - 1);

    // En vandret kant hele vejen hen over pladsen, mellem linje y og y + 1.
    private static bool Edge(PixelImage img, int x, int y)
    {
        var px = img.Data; int a = y * img.Width + x, b = a + img.Width, hits = 0;
        for (int i = 2; i < Size - 2; i++)
        {
            int p = px[a + i], q = px[b + i];
            if (Math.Abs((p & 255) - (q & 255)) > 9 || Math.Abs(((p >> 8) & 255) - ((q >> 8) & 255)) > 9 || Math.Abs(((p >> 16) & 255) - ((q >> 16) & 255)) > 9) hits++;
        }
        return hits > (Size - 4) * 0.6;
    }
}

/// <summary>
/// Husker de ikoner, der har været i rækken for nylig. En Stinger varer kun 30 sekunder, så man kan bruge den først og pege på den bagefter.
/// Det er kun små billeder i hukommelsen; de er væk, når BSS Boost Overlay lukkes.
/// </summary>
public sealed class RecentIcons
{
    public sealed record Seen(RowIcon Icon, int Slot, double First, double Last, int Times);
    private readonly List<Seen> _all = [];

    /// <summary>Det nyeste først.</summary>
    public Seen[] List => [.. _all.Where(s => s.Times >= 2).OrderByDescending(s => Math.Round(s.First, 1)).ThenBy(s => s.Slot)];

    /// <param name="known">Buffs, BSS Boost Overlay allerede kender. Dem er der ingen grund til at pege på.</param>
    public void Look(PixelImage top, int row, double now, IEnumerable<BuffReading> known, IReadOnlyList<D.Rectangle> ignore)
    {
        var taken = known.Select(r => r.X + r.IconSize / 2).ToArray(); int count = RowFrame.At(top, row).Count, end = KeyPrompt.Find(top)?.Left ?? int.MaxValue;
        for (int k = 0; k < count; k++)
        {
            int x = k * RowIcon.Size;
            if (x + RowIcon.Size > end || taken.Any(c => Math.Abs(c - x - 19) < 24) || !RowFrame.Has(top, k, row) || ignore.Any(r => r.IntersectsWith(new D.Rectangle(x, row, RowIcon.Size, RowIcon.Size)))) continue;
            int at = -1;
            foreach (int i in Enumerable.Range(0, _all.Count).OrderBy(i => Math.Abs(_all[i].Slot - k)))
                if (_all[i].Icon.Score(top, x, row, RowIcon.Size, RowFinder.Known) >= RowFinder.Known) { at = i; break; }
            if (at >= 0) { _all[at] = _all[at] with { Slot = k, Last = now, Times = _all[at].Times + 1 }; continue; }
            var icon = new RowIcon(top.Cut(new D.Rectangle(x, row, RowIcon.Size, RowIcon.Size), 0).Pixels);
            if (icon.Usable) _all.Add(new Seen(icon, k, now, now, 1));
        }
        // Set én gang og aldrig mere: det var noget, der bevægede sig.
        _all.RemoveAll(s => (s.Times < 2 && now - s.Last > 3) || now - s.Last > 900);
        while (_all.Count > 60) _all.Remove(_all.MinBy(s => s.Last)!);
    }
}

/// <summary>Et ikon, der følges i rækken lige nu, med dets ur. Doubt er, hvor mange sekunder tiden kan være forkert til hver side.</summary>
/// <param name="Seconds">Tid tilbage, da billedet blev taget. null, når tiden ikke kan aflæses.</param>
/// <param name="Exact">BSS Boost Overlay så den begynde. Ellers er tiden målt på, hvor tømt ikonet er, og så er den kun cirka.</param>
public sealed record IconNow(string Name, RowIcon Icon, double? Seconds, double Duration, int? Stacks, bool Exact, double Time, double Doubt = 0)
{
    public double? Left(double now) => Seconds is { } s ? Math.Max(0, s - (now - Time)) : null;
}

/// <summary>Uret til Stinger og field boost. Bruger det samme ur som fliserne, og kender desuden starten, når rækken var synlig, da ikonet kom.</summary>
public sealed class IconTimer(string kind, double duration)
{
    private readonly BuffDef _def = new(kind, kind, (0, 0, 0), duration, 99);
    private BuffTracker _tracker = new(new BuffDef(kind, kind, (0, 0, 0), duration, 99));
    private RowIcon? _icon;
    private double _end = double.NegativeInfinity, _seen = double.NegativeInfinity, _popped = double.NegativeInfinity, _born = double.NegativeInfinity;
    private double _fullSince = double.PositiveInfinity, _solidSince = double.PositiveInfinity, _underSince = double.PositiveInfinity, _overSince = double.PositiveInfinity;
    private int _away, _hits;
    /// <summary>Sidste gang ikonet blev set, eller noget dækkede for det. Et boost løber jo videre, mens et vindue ligger foran.</summary>
    private double _known = double.NegativeInfinity, _first;
    /// <summary>Så længe skal ikonet være fyldt op igen, før det tæller som fornyet, når hoppet ikke blev set.</summary>
    private readonly double _patience = duration > 60 ? 4 : 0.3;

    public IconNow? Update((int Center, double Score, RowIcon Icon, int Size)? hit, PixelImage img, int row, double now, (int Left, int Right)? prompt, bool hidden)
    {
        if (hit is { } h)
        {
            if (h.Icon != _icon) { if (_icon is not null && now - _seen < 2) _away = 0; _icon = h.Icon; _tracker = new BuffTracker(_def); _end = double.NegativeInfinity; _hits = 0; }
            else if (now - _seen > 2) { if (now - _known > (duration > 60 && _end > now ? 30 : 2)) _end = double.NegativeInfinity; _hits = 0; }
            if (_hits == 0) _first = now;
            int x = h.Center - h.Size / 2, y = row + (RowIcon.Size - h.Size) / 2; var (low, high, clear, solid) = h.Icon.Fill(img, x, y, h.Size); bool full = low >= 0.95;
            // Den er lige startet: rækken var synlig uden den, eller den er fyldt helt op igen. Ikonet hopper også kun, når den fornyes.
            bool pops = Math.Abs(h.Size - RowIcon.Size) >= 3 && now - _popped > 1.5 && _hits > 20;
            double? was = _tracker.State(now) is { Active: true } b ? b.Fraction : null; 
            // Den er ny, hvis rækken var synlig uden den lige før. Mens den hopper frem, kan bunden ikke altid måles, så den har et øjeblik.
            if (_away >= 5) _born = now;
            bool start = full && now - _born < 1.5, again = full && pops;
            if (!full) _fullSince = double.PositiveInfinity; else if (clear && double.IsInfinity(_fullSince)) _fullSince = now;
            if (!solid) _solidSince = double.PositiveInfinity; else if (double.IsInfinity(_solidSince)) _solidSince = now;
            // Hele bunden er ensfarvet igen: den er fornyet. Er den bare næsten fuld, skal det holde lidt længere, før det tæller.
            bool anew = was < 0.94 && now - _solidSince >= (duration > 60 ? 0.5 : 0.1);
            bool filled = anew || (clear && was < 0.9 && now - _fullSince > (_tracker.Fits(_end) && _end > now ? duration > 60 ? 32 : 0.9 : _patience));
            bool fresh = false;
            if (start || again || filled) { _end = (start ? _born : anew ? _solidSince : filled && !again ? _fullSince : now) + duration; if (start) _born = double.NegativeInfinity; _tracker = new BuffTracker(_def); was = null; fresh = true; if (again) _popped = now; }
            _away = 0; _hits++; _seen = _known = now;
            // Tiden kan kun gå ned, til ikonet bliver fyldt helt op. Alt andet, der peger opad, er spillet bagved, der skinner igennem.
            // Er slutningen kendt, måles der op mod den, så uret ikke kan kravle opad i små skridt.
            if (!fresh && _end > now && _tracker.Fits(_end)) was = (_end - now) / duration;
            // Viser ikonet i lang tid i træk klart mere, end uret siger, er det uret, der er forkert. Så måles der forfra.
            if (!clear || !(low > was + 0.1)) _overSince = double.PositiveInfinity; else if (double.IsInfinity(_overSince)) _overSince = now;
            else if (now - _overSince > (duration > 60 ? 20 : 1.5)) { _tracker = new BuffTracker(_def); _end = double.NegativeInfinity; was = null; _overSince = double.PositiveInfinity; }
            // Bunden kan heller ikke pludselig være tømt. Så er det spillet, der har gjort hele skærmen mørk, eller noget, der dækker.
            bool dropped = clear && high < was - 0.08;
            if (!dropped) _underSince = double.PositiveInfinity; else if (double.IsInfinity(_underSince)) _underSince = now;
            else if (now - _underSince > (duration > 60 ? 20 : 2.5)) { _tracker = new BuffTracker(_def); _end = double.NegativeInfinity; was = null; dropped = false; _underSince = double.PositiveInfinity; }
            if (clear && !dropped && !(low > was + 0.04)) _tracker.Update(new BuffReading(x, y, low, high, h.Icon.ReadStacks(img, x, y, h.Size), h.Score, h.Size), now, prompt);
            else _tracker.Hold(now);
        }
        else if (hidden) { _tracker.Hold(now); _away = 0; _known = now; }
        else { _tracker.Update(null, now, prompt); if (now - _seen > 1) _away++; }

        if (_icon is null) return null;
        var s = _tracker.State(now);
        if (!s.Active)
        {
            if (_hits < 2 || now - _seen > 0.3) return null;
            if (_end > now) return new IconNow(_icon.Name, _icon, _end - now, duration, null, true, now);
            // Intet at måle på endnu: så ved vi kun, at det højst kan vare så længe endnu.
            double most = duration > 60 ? Math.Max(0, duration - (now - _first)) / 2 : 0;
            return new IconNow(_icon.Name, _icon, most > 0 ? most : null, duration, null, false, now, most);
        }
        bool exact = _tracker.Fits(_end);
        // Begyndelsen blev ikke set, men bunden er gået en linje ned imens. Så er slutningen kendt næsten lige så godt.
        if (!exact && _tracker.Doubt < 0.006 * duration) return new IconNow(_icon.Name, _icon, s.Seconds, duration, s.Stacks, true, now);
        // Dækker tegningen det meste af bunden (fx træstubben), kan tiden kun måles groft. Så skrives den som "9-12m".
        return new IconNow(_icon.Name, _icon, exact ? _end - now : s.Seconds, duration, s.Stacks, exact, now, exact ? 0 : _tracker.Doubt);
    }
}
