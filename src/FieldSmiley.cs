using System;
using System.Collections.Generic;
using D = System.Drawing;

namespace BssOverlay;

/// <summary>
/// Finder Digital Bees Smiley på fieldet: en helt sort skive med tynde, lilla streger.
/// Skiven drejer og ligger på skrå, så der ledes efter farverne og ikke efter en bestemt tegning.
/// </summary>
public static class FieldSmiley
{
    private const int Cell = 8, TopEdge = 115;
    [ThreadStatic] private static byte[]? _kind;
    /// <summary>Så mange lilla streg-pixels skal der mindst være i skiven. På 214 spilbilleder gav 14 Smileys mindst 24, også dem på skrå.</summary>
    public const int Need = 24;

    /// <summary>Det bedste sted og hvor mange lilla pixels, der er i det.</summary>
    /// <param name="ignore">Overlayets egne vinduer. Corruption-flisen har det samme ansigt på.</param>
    public static (int Score, D.Point Where) Find(PixelImage img, IReadOnlyList<D.Rectangle> ignore)
    {
        int width = img.Width, cw = width / Cell, ch = img.Height / Cell; var data = img.Data;
        // 1 er sort, 2 er ægte magenta: lige meget rød og blå og næsten ingen grøn. Precision-lilla er mere blå.
        if (_kind?.Length == data.Length) Array.Clear(_kind); else _kind = new byte[data.Length];
        var kind = _kind; var purple = new int[cw, ch]; var black = new int[cw + 1, ch + 1]; // sort: summer fra øverste venstre hjørne
        for (int cy = 0; cy < ch; cy++)
            for (int cx = 0; cx < cw; cx++)
            {
                int p = 0, b = 0; var here = new D.Rectangle(cx * Cell, cy * Cell, Cell, Cell);
                if (!Skip(here))
                    for (int y = here.Top; y < here.Bottom; y++)
                        for (int i = y * width + here.Left, end = i + Cell; i < end; i++)
                        {
                            int v = data[i], r = (v >> 16) & 255, g = (v >> 8) & 255, l = v & 255;
                            if (r < 46 && g < 46 && l < 46) { // skiven er 5-37, mørke vægge er 45-61
                                if (Math.Max(r, Math.Max(g, l)) - Math.Min(r, Math.Min(g, l)) < 24) { kind[i] = 1; b++; continue; } }
                            if (r > 58 && l > 58 && Math.Abs(r - l) < 30 && g * 2 < Math.Min(r, l)) { kind[i] = 2; p++; }
                        }
                purple[cx, cy] = p;
                black[cx + 1, cy + 1] = b + black[cx, cy + 1] + black[cx + 1, cy] - black[cx, cy];
            }

        // Kun tynde streger midt i noget sort tæller. En lilla flade taler imod.
        var lines = new int[cw + 1, ch + 1]; var cells = new int[cw + 1, ch + 1]; var flat = new int[cw + 1, ch + 1];
        for (int cy = 0; cy < ch; cy++)
            for (int cx = 0; cx < cw; cx++)
            {
                int thin = 0, thick = 0;
                if (purple[cx, cy] > 0 && cx > 0 && cy > 0 && cx < cw - 1 && cy < ch - 1)
                    for (int y = cy * Cell; y < (cy + 1) * Cell; y++)
                        for (int x = cx * Cell; x < (cx + 1) * Cell; x++)
                        {
                            if (kind[y * width + x] != 2) continue;
                            int near = Count(x, y, 2, 2);
                            if (near >= 22) thick++; else if (near <= 17 && Count(x, y, 4, 1) >= 22) thin++;
                        }
                lines[cx + 1, cy + 1] = thin + lines[cx, cy + 1] + lines[cx + 1, cy] - lines[cx, cy];
                flat[cx + 1, cy + 1] = thick + flat[cx, cy + 1] + flat[cx + 1, cy] - flat[cx, cy];
                cells[cx + 1, cy + 1] = (thin > 1 ? 1 : 0) + cells[cx, cy + 1] + cells[cx + 1, cy] - cells[cx, cy];
            }

        (int Score, D.Point Where) best = (0, default);
        foreach (int n in new[] { 5, 7, 9, 13, 17 }) // skiven er mindre, når kameraet er længere væk
            for (int cy = 0; cy + n <= ch; cy++)
                for (int cx = 0; cx + n <= cw; cx++)
                {
                    int p = Sum(lines, cx, cy, n);
                    if (p <= best.Score || Sum(cells, cx, cy, n) < 5 || Sum(flat, cx, cy, n) > p * 0.35) continue;
                    // Er næsten det hele sort, er det ikke en skive, men et mørkt sted.
                    double dark = Sum(black, cx, cy, n) / (double)(n * n * Cell * Cell);
                    if (dark is < 0.17 or > 0.5) continue;
                    best = (p, new D.Point((cx * 2 + n) * Cell / 2, (cy * 2 + n) * Cell / 2));
                }
        return best;

        int Count(int x, int y, int reach, byte what)
        {
            int n = 0;
            for (int j = Math.Max(0, y - reach); j <= Math.Min(img.Height - 1, y + reach); j++)
                for (int i = Math.Max(0, x - reach); i <= Math.Min(width - 1, x + reach); i++) if (kind[j * width + i] == what) n++;
            return n;
        }
        bool Skip(D.Rectangle c)
        {
            if (c.Top < TopEdge || (c.Bottom > img.Height - 165 && Math.Abs(c.Left - img.Width / 2) < 340)) return true; // buffs og hotbar
            if (c.Right > img.Width - 400 && c.Bottom > img.Height - 380) return true; // beskederne nederst til højre: "corrupted the ... Field" er lilla på sort
            foreach (var r in ignore) if (r.IntersectsWith(c)) return true;
            return false;
        }
        static int Sum(int[,] s, int x, int y, int n) => s[x + n, y + n] - s[x, y + n] - s[x + n, y] + s[x, y];
    }
}
