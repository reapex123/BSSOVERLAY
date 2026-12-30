using System;
using System.Collections.Generic;
using System.Linq;

namespace BssOverlay;

/// <summary>Læser spillets hvide tal med sort kant, fx "x10" på en buff eller "22" på en tæller.</summary>
public static class DigitReader
{
    private const int Threshold = 150, GridW = 5, GridH = 7;

    public sealed record Glyph(int Left, int Top, int[,] Pixels)
    {
        public int Width => Pixels.GetLength(0);
        public int Height => Pixels.GetLength(1);
    }

    /// <param name="count">Kræv præcis så mange cifre. 0 = ét eller to.</param>
    /// <summary>Tallet i området. Found er false, når der slet ikke står noget; Value er null, når det ikke kan læses sikkert.</summary>
    public static (bool Found, int? Value) Read(PixelImage img, int x0, int y0, int w, int h, double scale = 1, int count = 0, int light = Threshold, bool inside = false, bool white = false)
    {
        // Spillets tal har altid en tyk sort (eller meget mørk) kant. Uden sort er det bare lyse dele af ikonet.
        int black = 0;
        for (int i = 0; i < w; i++)
            for (int j = 0; j < h; j++)
                if (img.Contains(x0 + i, y0 + j) && img[x0 + i, y0 + j] is var p && p.R + p.G + p.B < 135) black++;
        if (black < 20) return (false, null);

        var glyphs = Glyphs(img, x0, y0, w, h, light, white);
        if (inside) glyphs.RemoveAll(g => g.Top == 0 || g.Left == 0 || g.Left + g.Width == w || g.Top + g.Height == h); // rører kanten: det er spillet bagved
        // Cifre er 11-13 pixels høje, "x" er kun ca. 9. Det skiller dem ad.
        var digits = glyphs.Where(g => g.Height >= 10.6 * scale && g.Height <= 14.4 * scale && g.Width >= 2 && g.Width <= 11.4 * scale).ToList();
        if (digits.Count == 0) return (glyphs.Any(g => g.Height >= 6.6 * scale && g.Height <= 10.4 * scale && g.Width >= 5.6 * scale && g.Width <= 10.4 * scale), null);
        if (count > 0 ? digits.Count != count : digits.Count > 2) return (true, null);
        if ( digits.Max(g => g.Top) - digits.Min(g => g.Top) > 2) return (true, null);
        int value = 0;
        foreach (var g in digits)
        {
            if (Classify(g) is not { } d) return (true, null);
            value = value * 10 + d;
        }
        return (true, value);
    }

    private static int? Classify(Glyph g)
    {
        string n = Normalize(g.Pixels);
        var ranked = DigitTemplates.All
            .GroupBy(t => t.Digit)
            .Select(group => (Digit: group.Key, Dist: group.Min(t => Distance(t.Grid, n))))
            .OrderBy(t => t.Dist).Take(2).ToArray();
        // Skal både ligne godt og være tydeligt bedre end nummer to.
        return ranked[0].Dist < 1.5 && ranked[1].Dist - ranked[0].Dist > 0.3 ? ranked[0].Digit : null;
    }

    private static double Distance(string a, string b)
    {
        int sum = 0;
        for (int i = 0; i < a.Length; i++) sum += Math.Abs(a[i] - b[i]);
        return sum / (double)a.Length;
    }

    /// <summary>Sammenhængende hvide figurer fra venstre mod højre.</summary>
    /// <param name="white">Ikonet er selv lyst (Pop Star). Så tæller farvede punkter mindre, og kun det helt hvide er tal.</param>
    public static List<Glyph> Glyphs(PixelImage img, int x0, int y0, int w, int h, int light = Threshold, bool white = false)
    {
        var lum = new int[w, h];
        for (int i = 0; i < w; i++)
            for (int j = 0; j < h; j++)
                if (img.Contains(x0 + i, y0 + j))
                {
                    var p = img[x0 + i, y0 + j];
                    lum[i, j] = Math.Min(p.R, Math.Min(p.G, p.B));
                    if (white) lum[i, j] = Math.Max(0, 2 * lum[i, j] - Math.Max(p.R, Math.Max(p.G, p.B)));
                }

        var seen = new bool[w, h];
        var found = new List<Glyph>();
        var todo = new Stack<(int X, int Y)>();
        for (int i = 0; i < w; i++)
            for (int j = 0; j < h; j++)
            {
                if (seen[i, j] || lum[i, j] < light) continue;
                var part = new List<(int X, int Y)>();
                todo.Push((i, j)); seen[i, j] = true;
                while (todo.Count > 0)
                {
                    var (a, b) = todo.Pop();
                    part.Add((a, b));
                    for (int n = Math.Max(0, a - 1); n <= Math.Min(w - 1, a + 1); n++)
                        for (int m = Math.Max(0, b - 1); m <= Math.Min(h - 1, b + 1); m++)
                            if (!seen[n, m] && lum[n, m] >= light) { seen[n, m] = true; todo.Push((n, m)); }
                }
                int l = part.Min(q => q.X), r = part.Max(q => q.X), t = part.Min(q => q.Y), d = part.Max(q => q.Y);
                if (part.Count < 8 || d - t < 5) continue; // støv
                var g = new int[r - l + 1, d - t + 1];
                foreach (var (a, b) in part) g[a - l, b - t] = lum[a, b];
                found.Add(new Glyph(l, t, g));
            }
        return found.OrderBy(f => f.Left).ToList();
    }

    /// <summary>Skalerer et tegn til 5×7 felter med værdier 0-9, så det kan sammenlignes med skabelonerne.</summary>
    public static string Normalize(int[,] g)
    {
        int w = g.GetLength(0), h = g.GetLength(1);
        const int sub = 6;
        var s = new char[GridW * GridH];
        for (int j = 0; j < GridH; j++)
            for (int i = 0; i < GridW; i++)
            {
                double sum = 0;
                for (int a = 0; a < sub; a++)
                    for (int b = 0; b < sub; b++)
                        sum += g[(int)((i + (a + 0.5) / sub) * w / GridW), (int)((j + (b + 0.5) / sub) * h / GridH)];
                s[j * GridW + i] = (char)('0' + (int)Math.Round(sum / (sub * sub) / 255 * 9));
            }
        return new string(s);
    }
}
