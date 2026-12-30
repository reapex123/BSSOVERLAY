using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BssOverlay;

/// <summary>
/// Læser tallet på de runde tællere (X-Flame, Scorching Star, Star Saw og Coconut Combo). Spillet skriver det altid med samme skrift og
/// slutter det samme sted, så hvert ciffer sammenlignes direkte med, hvordan det ser ud. Derfor gør det ikke noget, at der er
/// hvide blomster eller et lysglimt bagved, og et ciffer, der ikke kan læses, bliver aldrig bare sprunget over (29 blev før til 2).
/// </summary>
public static class CircleDigits
{
    private const int Wide = 12, High = 16;
    /// <summary>Hvor det sidste ciffer står i forhold til cirklens ikon.</summary>
    private const int UnitX = 23, UnitY = 18;

    /// <param name="Spots">De punkter, der er ciffer eller sort kant. Resten er spillet bagved.</param>
    /// <param name="Values">Hvor lyst hvert punkt er, med gennemsnit 0 og længde 1.</param>
    private sealed record Shape(int Digit, (int X, int Y)[] Spots, float[] Values, int[] White, int[] Black, (int X, int Y)[] Ink);

    private static readonly Shape[] Shapes = Load();

    private static Shape[] Load()
    {
        using var reader = new StreamReader(Catalog.IconStream("digits")); var all = new List<Shape>();
        while (reader.ReadLine() is { Length: > Wide * High } line)
        {
            var at = Enumerable.Range(0, Wide * High).Where(i => line[i + 1] != '.').ToArray();
            var v = at.Select(i => (line[i + 1] - 'a') / 20f).ToArray(); var ink = at.Where((_, n) => v[n] >= 0.5f).Select(i => (i % Wide, i / Wide)).ToArray(); float mean = v.Average(); v = [.. v.Select(q => q - mean)];
            float length = MathF.Sqrt(v.Sum(q => q * q));
            all.Add(new Shape(line[0] - '0', [.. at.Select(i => (i % Wide, i / Wide))], [.. v.Select(q => q / length)],
                [.. Enumerable.Range(0, v.Length).Where(i => v[i] > 0.3f)], [.. Enumerable.Range(0, v.Length).Where(i => v[i] < -0.3f)], ink));
        }
        return [.. all];
    }

    private readonly record struct Guess(int Digit, double Score, double Next, Shape? Shape, int Left)
    {
        public bool Clear => Score - Next > 0.03;
    }

    /// <param name="x">Venstre side af cirklens ikon (35 pixels).</param>
    /// <returns>Tallet, eller null, når det ikke kan læses sikkert.</returns>
    public static int? Read(PixelImage img, int x, int y) => Read(img, x, y, null);

    /// <param name="ink">Her lægges de pixels, tallet fylder.</param>
    public static int? Read(PixelImage img, int x, int y, List<(int X, int Y)>? ink)
    {
        Guess unit = default;
        for (int dx = -1; dx <= 1; dx++) { var g = Best(img, x + UnitX + dx, y + UnitY); if (g.Score > unit.Score) unit = g; }
        if (unit.Score < 0.86 || !unit.Clear) return null;
        // Tallet foran begynder længere til højre, når det sidste er et smalt 1-tal.
        int step = unit.Digit == 1 ? 5 : 10; Guess ten = default;
        for (int back = step - 1; back <= step + 2; back++) { var g = Best(img, x + UnitX - back, y + UnitY); if (g.Score > ten.Score) ten = g; }
        if (ten.Score < 0.6) { Mark(unit); return unit.Digit; }
        // Der står noget foran. Kan det ikke læses, må det halve tal ikke bruges.
        if (!(ten.Score > 0.84 && ten.Clear && ten.Digit > 0)) return null;
        Mark(unit); Mark(ten); return ten.Digit * 10 + unit.Digit;

        void Mark(Guess g) { if (ink is not null && g.Shape is { } s) foreach (var (i, j) in s.Ink) ink.Add((g.Left + i, y + UnitY + j)); }
    }

    private static Guess Best(PixelImage img, int left, int top)
    {
        if (left < 0 || top < 0 || left + Wide > img.Width || top + High > img.Height) return default;
        Span<float> seen = stackalloc float[Wide * High];
        for (int j = 0; j < High; j++)
            for (int i = 0; i < Wide; i++) { int p = img.Data[(top + j) * img.Width + left + i]; seen[j * Wide + i] = Math.Min((p >> 16) & 255, Math.Min((p >> 8) & 255, p & 255)); }
        Span<double> best = stackalloc double[10]; best.Clear(); Span<int> which = stackalloc int[10]; int at = -1;
        foreach (var s in Shapes)
        {
            at++; float mean = 0; foreach (var (i, j) in s.Spots) mean += seen[j * Wide + i]; mean /= s.Spots.Length;
            float same = 0, power = 0;
            for (int n = 0; n < s.Spots.Length; n++) { var (i, j) = s.Spots[n]; float v = seen[j * Wide + i] - mean; same += v * s.Values[n]; power += v * v; }
            double score = same / (Math.Sqrt(power) + 1e-3);
            if (score <= best[s.Digit]) continue;
            // Tallet skal være tydeligt lysere end sin kant.
            float white = 0, black = 0;
            foreach (int n in s.White) white += seen[s.Spots[n].Y * Wide + s.Spots[n].X];
            foreach (int n in s.Black) black += seen[s.Spots[n].Y * Wide + s.Spots[n].X];
            if (s.White.Length > 0 && s.Black.Length > 0 && white / s.White.Length - black / s.Black.Length > 45) { best[s.Digit] = score; which[s.Digit] = at; }
        }
        int first = 0, second = 1; if (best[1] > best[0]) (first, second) = (1, 0);
        for (int d = 2; d < 10; d++) if (best[d] > best[first]) (second, first) = (first, d); else if (best[d] > best[second]) second = d;
        return new Guess(first, best[first], best[second], best[first] > 0 ? Shapes[which[first]] : null, left);
    }
}

/// <summary>
/// Husker en tællers tal fra gang til gang. Går den lidt op, vises det med det samme. Falder den, eller hopper den langt, skal
/// det nye tal ses to gange, for det gør den kun, når den begynder forfra.
/// </summary>
public sealed class CountMemory
{
    private int? _next;
    private double _readAt = double.NegativeInfinity;
    public int? Value { get; private set; }
    /// <summary>Hvornår cirklen sidst var på skærmen.</summary>
    public double Seen { get; private set; } = double.NegativeInfinity;

    public void Update(int? read, double now)
    {
        if (now - Seen > 1.5) { Value = null; _next = null; }
        Seen = now;
        if (read is { } v)
        {
            if (Value is not { } old || v == old || v == _next || (v > old && v - old <= 6)) Value = v;
            _next = v; _readAt = now;
        }
        else if (now - _readAt > 2) Value = null; // hellere intet end et gammelt tal
    }
}
