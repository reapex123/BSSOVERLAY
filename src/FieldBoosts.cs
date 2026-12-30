using System;
using System.Collections.Generic;
using System.Linq;

namespace BssOverlay;

/// <summary>
/// Følger alle field boosts i rækken på én gang, hvert med sit eget ur. Så ved BSS Boost Overlay hele tiden, hvilket field der har det højeste boost,
/// også når det skifter, og tiden på de andre er klar, i samme øjeblik de bliver vist.
/// </summary>
public sealed class FieldBoosts
{
    private sealed class Track(RowIcon icon, int number)
    {
        public readonly RowIcon Icon = icon; public readonly RowIcon[] Only = [icon];
        // De ikoner, der ikke er set, bliver ledt efter overalt på skift, så arbejdet er fordelt.
        public readonly RowFinder Finder = new(Every, number * 3);
        public readonly IconTimer Timer = new("fieldboost", 900);
        public double Seen = double.NegativeInfinity;
    }
    private const int Every = 54;
    private Track[] _tracks = [];
    private RowIcon[] _icons = [];
    private string? _shown;

    /// <param name="mine">Ligger et af BSS Boost Overlays egne vinduer oven på pladsen med midten her?</param>
    /// <param name="covered">Et andet vindue dækker rækken.</param>
    /// <returns>Alle de boosts, der er i gang lige nu.</returns>
    public IconNow[] Update(PixelImage top, int row, RowIcon[] icons, double now, (int Left, int Right)? prompt, Func<int, bool> mine, bool covered)
    {
        if (!ReferenceEquals(icons, _icons))
        {
            _icons = icons; int n = 0;
            _tracks = [.. icons.Select(i => _tracks.FirstOrDefault(t => t.Icon == i) ?? new Track(i, n++))];
        }
        var hits = new List<(Track Track, (int Center, double Score, RowIcon Icon, int Size) Hit)>();
        foreach (var t in _tracks) if (t.Finder.Find(top, row, t.Only) is { } hit) hits.Add((t, hit));
        // Der er kun ét ikon på hver plads. Det, der var der i forvejen, bliver, medmindre et andet passer meget bedre.
        var kept = new List<(Track Track, (int Center, double Score, RowIcon Icon, int Size) Hit)>();
        foreach (var h in hits.OrderByDescending(h => h.Hit.Score + (now - h.Track.Seen < 1 ? 0.1 : 0)))
            if (kept.Any(k => Math.Abs(k.Hit.Center - h.Hit.Center) < 24)) h.Track.Finder.Forget(); else kept.Add(h);
        var list = new List<IconNow>();
        foreach (var t in _tracks)
        {
            (int Center, double Score, RowIcon Icon, int Size)? hit = null;
            foreach (var k in kept) if (k.Track == t) hit = k.Hit;
            bool own = hit is { } h && mine(h.Center); if (hit is not null) t.Seen = now;
            if (t.Timer.Update(own ? null : hit, top, row, now, prompt, own || (covered && hit is null)) is { } on) list.Add(on);
        }
        return [.. list];
    }

    /// <summary>Det boost, der skal vises.</summary>
    /// <param name="only">De fields, brugeren har valgt. Er der ingen, gælder det dem alle.</param>
    public IconNow? Pick(IReadOnlyList<IconNow> all, IReadOnlyCollection<string> only)
    {
        var best = Highest(all, only, _shown); _shown = best?.Name; return best;
    }

    /// <summary>Flest stacks vinder. Er to lige høje, er det den med mest tid tilbage, men den, der vises, bliver stående, hvis forskellen er lille.</summary>
    public static IconNow? Highest(IReadOnlyList<IconNow> all, IReadOnlyCollection<string> only, string? shown)
    {
        var can = all.Where(b => only.Count == 0 || only.Contains(b.Name)).ToList(); if (can.Count == 0) return null;
        int most = can.Max(b => b.Stacks ?? 1); can.RemoveAll(b => (b.Stacks ?? 1) < most);
        var longest = can.MaxBy(b => b.Seconds ?? -1)!;
        return can.FirstOrDefault(b => b.Name == shown) is { } same && (same.Seconds is null || longest.Seconds is null || longest.Seconds < same.Seconds + 10) ? same : longest;
    }

    /// <summary>Alle de fields, man kan vælge.</summary>
    public static readonly string[] Names = [.. RowIcons.BuiltInBoosts.Select(i => i.Name).Order(StringComparer.Ordinal)];
}