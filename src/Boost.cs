using System;
using System.Collections.Generic;
using System.Linq;

namespace BssOverlay;

/// <summary>
/// Regner sammen, hvor meget mere pollen de buffs, der kan ses, giver på blomster i hivens farve.
/// Kun værdier med en kilde er med: bsswiki.com (Baby Love, Bear Morph, Red Boost, Pollen Mark, Scorching Star, Flame Heat) og sportskeeda.com (Inspire).
/// </summary>
public static class PollenBoost
{
    public sealed record Part(string Label, double Times, double? Seconds);

    private static readonly string[] Bears = ["polar", "motherbear", "sciencebear", "blackbear", "brownbear", "pandabear"];

    private static readonly Dictionary<string, Func<int, double>> Values = new()
    {
        ["inspire"] = n => 1 + n,                       // x2 for én. At hver ekstra lægger 100 % til, er et skøn.
        ["babylove"] = _ => 2,
        ["redboost"] = n => 1 + 0.2 * n,                // x1.2 for én, lægges sammen
        ["pollenmark"] = n => 1 + 0.5 * Math.Min(n, 3), // x1.5 for ét, x2.5 for tre
        ["blueboost"] = n => 1 + 0.2 * n,               // som Red Boost
        ["whiteboost"] = n => 1 + 0.2 * n,
        ["aura"] = n => 1 + 0.02 * Math.Min(n, 10),     // x1.02 for hver
        ["popstar"] = _ => 2,                           // x2 til x4.5, også her det mindste
        ["star"] = _ => 2,                              // vokser op til x5, men hvor hurtigt er ukendt. Derfor regnes med det mindste.
    };

    /// <summary>Det, der tæller med lige nu. Bjørnene tæller som én, da vi ikke ved, om de kan lægges oven i hinanden.</summary>
    public static List<Part> Parts(Snapshot snap)
    {
        var parts = new List<Part>();
        BuffState? bear = null;
        foreach (var b in Catalog.Buffs)
        {
            var s = snap[b];
            if (!s.Active) continue;
            if (Bears.Contains(b.Id)) { if (bear is null || s.Seconds > bear.Seconds) bear = s; }
            // Målt på optagelser: spillet skriver x2.00 på et fuldt ikon, og tallet falder i takt med, at ikonet tømmes (65 % = x1.63).
            else if (b.Id == "flameheat") parts.Add(new(b.Label, 1 + s.Fraction, s.Seconds));
            else if (Values.TryGetValue(b.Id, out var times)) parts.Add(new(b.Label, times(Math.Max(1, s.Stacks ?? 1)), b.Duration > 0 && s.Timed ? s.Seconds : null));
        }
        if (bear is not null) parts.Add(new("Bear Morph", 2, bear.Timed ? bear.Seconds : null));
        return parts;
    }

    public static double Total(IEnumerable<Part> parts) => parts.Aggregate(1.0, (sum, p) => sum * p.Times);

    /// <summary>Hvor længe boostet bliver ved med at være stort nok, hvis der ikke kommer noget nyt.</summary>
    public static double? SecondsAbove(List<Part> parts, double target)
    {
        double total = Total(parts);
        foreach (var p in parts.Where(p => p.Seconds is not null).OrderBy(p => p.Seconds))
            if ((total /= p.Times) < target - 0.001) return p.Seconds;
        return null;
    }

    public static string Text(double times) => "x" + times.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
}
