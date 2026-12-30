using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using D = System.Drawing;

namespace BssOverlay;

/// <summary>Honning i alt og pr. sekund og pollen pr. sekund. Null betyder, at tallet ikke står der eller ikke kan læses sikkert.</summary>
public readonly record struct HoneyRead(long? Honey, long? HoneyRate, long? PollenRate);

/// <summary>
/// Læser tallene i spillets honning- og pollenfelt øverst på skærmen. Skriften bliver mindre, jo længere tallet er, helt ned til
/// 6 pixels, så hvert ciffer måles op og sammenlignes med, hvordan det ser ud i flere størrelser. Kommaerne og "/sec)" bruges til
/// at opdage, hvis der mangler et ciffer. Så bliver tallet afvist i stedet for at blive forkert.
/// </summary>
public static class HoneyReader
{
    // Felterne ligger fast i forhold til midten af spillet. Fra og til, i spillets pixels.
    private static readonly (int From, int To) HoneyTotal = (-236, -99), HoneyPerSec = (-97, -17), PollenPerSec = (199, 284);
    private const int Top = 28, High = 25, GridW = 8, GridH = 12;

    private sealed record Shape(int Digit, float[] Values);
    private readonly record struct Part(int L, int T, int R, int B) { public int W => R - L; public int H => B - T; }

    private static readonly Shape[] Shapes = Load();

    private static Shape[] Load()
    {
        using var reader = new StreamReader(Catalog.IconStream("honey_digits")); var all = new List<Shape>();
        while (reader.ReadLine() is { Length: > GridW * GridH } line)
        {
            var v = line[1..(1 + GridW * GridH)].Select(c => (float)(c - '0')).ToArray(); Level(v);
            all.Add(new Shape(line[0] - '0', v));
        }
        return [.. all];
    }

    /// <summary>Hvor på skærmen de tre tal står.</summary>
    public static D.Rectangle Area(int width) => new(width / 2 + HoneyTotal.From, Top, PollenPerSec.To - HoneyTotal.From, High);

    public static HoneyRead Read(PixelImage img)
    {
        int middle = img.Width / 2;
        if (middle + HoneyTotal.From < 0 || middle + PollenPerSec.To > img.Width || img.Height < Top + High) return default;
        long? total = Number(HoneyTotal, true, false);
        // Tjener man ingenting, skriver spillet slet ikke noget "pr. sekund". Så er det nul. Det gælder kun, når resten af feltet kan ses.
        return new HoneyRead(total, Rate(HoneyPerSec, true), Rate(PollenPerSec, false));

        long? Rate((int From, int To) box, bool yellow) => total is not null && Empty(box, yellow) ? 0 : Number(box, yellow, true);
        bool Empty((int From, int To) box, bool yellow)
        {
            int bright = 0;
            for (int y = 2; y < High - 2; y++)
                for (int x = box.From; x < (yellow ? -23 : 278); x++)
                {
                    int p = img.Data[(Top + y) * img.Width + middle + x], v = Math.Min((p >> 16) & 255, (p >> 8) & 255); if (!yellow) v = Math.Min(v, p & 255);
                    if (v >= 150 && ++bright >= 12) return false;
                }
            return true;
        }

        long? Number((int From, int To) box, bool yellow, bool rate)
        {
            int w = box.To - box.From; var light = new int[w * High]; var count = new int[256];
            for (int y = 0; y < High; y++)
                for (int x = 0; x < w; x++)
                {
                    int p = img.Data[(Top + y) * img.Width + middle + box.From + x], r = (p >> 16) & 255, g = (p >> 8) & 255;
                    // Honning er gul og pollen hvid. Den grønne bjælke bag pollen bliver mørk på den måde.
                    int v = Math.Min(r, g); if (!yellow) v = Math.Min(v, p & 255);
                    light[y * w + x] = v; count[v]++;
                }
            int peak = 255; for (int n = count[255]; n < 12 && peak > 0;) n += count[--peak];
            if (peak < 150) return null;
            // Er to cifre groet sammen, eller er et knækket, hjælper det at se efter ved en anden lysstyrke.
            foreach (double f in new[] { .42, .5, .58, .66, .34, .26 })
                if (Parse(light, w, 100 + (peak - 100) * f, rate, false) is { } value) return value;
            // To cifre ved siden af hinanden kan være groet helt sammen (især 44). Så deles de dér, hvor der er mørkest, og hver halvdel skal stadig ligne et ciffer.
            foreach (double f in new[] { .5, .58, .66, .74, .42 })
                if (Parse(light, w, 100 + (peak - 100) * f, rate, true) is { } value) return value;
            return null;
        }
    }

    private static long? Parse(int[] light, int w, double limit, bool rate, bool split)
    {
        var parts = Parts(light, w, limit);
        // Cifrene er de højeste af de brede tegn. Parenteser og skråstreg er smalle.
        int h = 0, top = 0;
        foreach (var q in parts)
            if (q.H is >= 5 and <= 14 && q.W >= .45 * q.H && q.T is >= 6 and <= 14 && (q.L > 4 || !rate))
                if (q.H > h) (h, top) = (q.H, q.T); else if (q.H == h) top = Math.Min(top, q.T);
        if (h == 0) return null;
        if (split) parts = [.. parts.SelectMany(q => q.W > h * 1.05 + 1 && q.W < 3.4 * h && Math.Abs(q.T - top) <= 1 && q.H <= h + 1 ? Split(light, w, q, Math.Max(2, (int)Math.Round(q.W / (.8 * h)))) : [q])];

        long value = 0; int digits = 0, group = 0, groups = 1, first = 0; Part last = default; int low = h > 6 ? h - 1 : h;
        foreach (var q in parts)
        {
            if (rate && q.L <= 4) continue;
            if (Math.Abs(q.T - top) > 1 || q.H < low || q.H > h + 1 || q.W < .3 * h)
            {
                if (digits > 0 && (q.H > h + 1 || q.T < top - 1 || (q.T < top && q.W <= .4 * h))) break; // skråstregen i "/sec"
                continue;
            }
            if (q.W > h * 1.05 + 1) return null;
            if (digits > 0)
            {
                double gap = (q.L + q.R - last.L - last.R) / 2.0;
                if (gap > 1.9 * h) break;
                if (gap > h + .6) { if (groups == 1 ? group > 3 : group != 3) return null; groups++; group = 0; } // her står et komma
            }
            else first = q.L;
            if (Classify(light, w, q) is not { } d) return null;
            value = value * 10 + d; digits++; group++; last = q;
            if (digits > 18) return null;
        }
        if (digits == 0 || (groups == 1 ? group > 3 : group != 3)) return null;
        if (first > (rate ? 1.2 * h + 8.6 : 6)) return null; // det første ciffer mangler
        int rest = parts.Where(q => q.L >= last.R).Select(q => q.R).DefaultIfEmpty(last.R).Max() - last.R;
        // Efter tallet står kun "/sec)", som altid er lidt over tre gange så bredt, som cifrene er høje.
        return rate ? rest >= 2.3 * h && rest <= 3.9 * h ? value : null : rest > 0 ? null : value;
    }

    /// <summary>Deler et bredt stykke i så mange cifre, som der er plads til, hver gang i den mørkeste kolonne tæt på det rigtige sted.</summary>
    private static List<Part> Split(int[] light, int w, Part q, int count)
    {
        var all = new List<Part>(); int from = q.L; double each = q.W / (double)count;
        for (int k = 1; k <= count; k++)
        {
            int to = q.R;
            if (k < count)
            {
                int middle = (int)Math.Round(q.L + k * each), reach = Math.Max(1, (int)(each * .25)), least = int.MaxValue;
                for (int x = middle - reach; x <= middle + reach; x++) { int sum = Math.Abs(x - middle); for (int y = q.T; y < q.B; y++) sum += light[y * w + x]; if (sum < least) { least = sum; to = x; } }
            }
            all.Add(new Part(from, q.T, to, q.B)); from = to;
        }
        return all;
    }

    private static int? Classify(int[] light, int w, Part q)
    {
        Span<float> v = stackalloc float[GridW * GridH];
        for (int j = 0; j < GridH; j++)
        {
            double y = q.T - 1 + (q.H + 1) * j / (GridH - 1.0); int y0 = (int)Math.Floor(y); double fy = y - y0;
            for (int i = 0; i < GridW; i++)
            {
                double x = q.L - 1 + (q.W + 1) * i / (GridW - 1.0); int x0 = (int)Math.Floor(x); double fx = x - x0;
                v[j * GridW + i] = (float)((At(x0, y0) * (1 - fx) + At(x0 + 1, y0) * fx) * (1 - fy) + (At(x0, y0 + 1) * (1 - fx) + At(x0 + 1, y0 + 1) * fx) * fy);
            }
        }
        Level(v);
        Span<float> best = stackalloc float[10]; best.Fill(-1);
        foreach (var s in Shapes) best[s.Digit] = Math.Max(best[s.Digit], Dot(s.Values, v));
        int first = 0; for (int d = 1; d < 10; d++) if (best[d] > best[first]) first = d;
        float next = -1; for (int d = 0; d < 10; d++) if (d != first) next = Math.Max(next, best[d]);
        return best[first] >= .8f && best[first] - next >= .02f ? first : null;

        int At(int x, int y) => light[Math.Clamp(y, 0, High - 1) * w + Math.Clamp(x, 0, w - 1)];
    }

    private static float Dot(float[] a, Span<float> b) { float sum = 0; for (int i = 0; i < a.Length; i++) sum += a[i] * b[i]; return sum; }

    /// <summary>Gennemsnit 0 og længde 1, så det er lige meget, hvor lyst der er.</summary>
    private static void Level(Span<float> v)
    {
        float mean = 0, power = 0; foreach (float f in v) mean += f; mean /= v.Length;
        for (int i = 0; i < v.Length; i++) { v[i] -= mean; power += v[i] * v[i]; }
        power = MathF.Sqrt(power) + 1e-6f; for (int i = 0; i < v.Length; i++) v[i] /= power;
    }

    /// <summary>Sammenhængende lyse tegn fra venstre mod højre.</summary>
    private static List<Part> Parts(int[] light, int w, double limit)
    {
        var seen = new bool[light.Length]; var all = new List<Part>(); var todo = new Stack<int>();
        for (int x = 0; x < w; x++)
            for (int y = 0; y < High; y++)
            {
                int at = y * w + x; if (seen[at] || light[at] < limit) continue;
                int l = x, r = x, t = y, b = y; seen[at] = true; todo.Push(at);
                while (todo.TryPop(out int p))
                {
                    int px = p % w, py = p / w; l = Math.Min(l, px); r = Math.Max(r, px); t = Math.Min(t, py); b = Math.Max(b, py);
                    for (int j = Math.Max(0, py - 1); j <= Math.Min(High - 1, py + 1); j++)
                        for (int i = Math.Max(0, px - 1); i <= Math.Min(w - 1, px + 1); i++)
                            if (!seen[j * w + i] && light[j * w + i] >= limit) { seen[j * w + i] = true; todo.Push(j * w + i); }
                }
                var q = new Part(l, t, r + 1, b + 1); if (q.H < 24) Add(q);
            }
        return [.. all.OrderBy(q => q.L)];

        // Et lille 7-tal kan knække i to stykker over hinanden. De hører sammen.
        void Add(Part q)
        {
            for (int k = 0; k < all.Count; k++)
            {
                var p = all[k]; var (a, b) = p.T < q.T ? (p, q) : (q, p); int l = Math.Min(p.L, q.L), r = Math.Max(p.R, q.R);
                if (Math.Min(p.R, q.R) > Math.Max(p.L, q.L) && b.T - a.B is (0 or 1) && r - l <= Math.Max(p.W, q.W) + 1 && b.B - a.T <= 9) { all[k] = new Part(l, a.T, r, b.B); return; }
            }
            all.Add(q);
        }
    }
}
