using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using D = System.Drawing;

namespace BssOverlay;

/// <summary>Én af spillets beskeder nederst til højre: en farvet bjælke med hvid tekst.</summary>
/// <param name="Even">Falsk, når den er halvt gennemsigtig og ligger over noget meget uens. Så kan teksten ikke læses sikkert, men den er der.</param>
public readonly record struct Bar(int Left, int Top, int Right, int Bottom, int Color, bool Even = true)
{
    public int Height => Bottom - Top;
}

/// <summary>
/// Finder bjælkerne med beskeder ("+2 Treats (from Puffshroom)") i højre side af spillet. De ligger under hinanden, den nyeste nederst,
/// og bliver mere og mere gennemsigtige, til de er væk. Husker, hvor bjælkernes kanter er.
/// </summary>
public sealed class MessageBars
{
    /// <summary>Så stort et stykke af spillets nederste højre hjørne ses igennem.</summary>
    public const int Wide = 380, High = 560;
    private const int MinHeight = 16, MaxHeight = 26, MinWidth = 240;

    public static D.Rectangle Area(int clientWidth, int clientHeight)
    {
        int w = Math.Min(Wide, clientWidth), h = Math.Min(High, clientHeight);
        return new D.Rectangle(clientWidth - w, clientHeight - h, w, h);
    }

    // Målt i spillet: fra 355 til 16 pixels fra højre kant. Rettes til, så snart en tydelig bjælke viser noget andet.
    private const int UsualLeft = -355, UsualRight = -16, MostVotes = 40;
    private int _left = UsualLeft, _right = UsualRight;
    private readonly Dictionary<(int L, int R), int> _votes = [];

    /// <summary>Bjælkerne fra øverst til nederst. To, der glider hen over hinanden, springes over, til de er kommet fra hinanden.</summary>
    public List<Bar> Find(PixelImage img)
    {
        Learn(img);
        var found = Find(img, _left, _right);
        // Er der ingen dér, hvor de plejer at være, ses der også efter på den plads, spillet normalt bruger.
        return found.Count == 0 && (_left, _right) != (UsualLeft, UsualRight) ? Find(img, UsualLeft, UsualRight) : found;
    }

    private static List<Bar> Find(PixelImage img, int fromLeft, int fromRight)
    {
        var found = new List<Bar>(); int l = img.Width + fromLeft, r = img.Width + fromRight;
        if (l < 0 || r > img.Width || r - l < MinWidth) return found;
        for (int y = 0; y < img.Height; y++)
        {
            if (Row(img, l, r, y) is not { } first) continue;
            int bottom = y + 1, color = first, free = Free(img, l, r, y, first) ? 1 : 0, inked = 0, tail = 0;
            while (bottom < img.Height && bottom - y <= MaxHeight)
            {
                if (Row(img, l, r, bottom) is { } next && RoundCut.Diff(next, color) <= 34)
                {
                    if (bottom - y == 2) color = next; // den øverste linje er blandet med spillet bagved
                    if (Free(img, l, r, bottom, next)) free++;
                    tail = 0;
                }
                // En lang besked fylder hele bjælken, og så står der bogstaver helt ude i enderne.
                else if (bottom - y > 2 && Inked(img, l, r, bottom, color)) { if (Free(img, l, r, bottom, color)) free++; inked |= 1 << (bottom - y); tail++; }
                else break;
                bottom++;
            }
            bottom -= tail; // under det sidste bogstav er der altid et stykke ren bjælke
            int high = bottom - y;
            // Uden for bjælken skal der være noget andet. Ellers er det bare himmel eller vand.
            if (high is >= MinHeight and <= MaxHeight && free * 2 > high) { int uneven = 0; for (int row = y; row < bottom; row++) if ((inked >> (row - y) & 1) == 0 && RoundCut.Diff(Mean(img, l + 1, row), Mean(img, r - 3, row)) > 40) uneven++; found.Add(new Bar(l, y, r, bottom, color, uneven < 2)); }
            y = bottom - 1;
        }
        return found;
    }

    /// <summary>Linjens farve, hvis den er farvet og ens i begge ender.</summary>
    private static int? Row(PixelImage img, int l, int r, int y)
    {
        int a = Mean(img, l + 1, y), b = Mean(img, r - 3, y);
        // En halvt gennemsigtig bjælke kan ligge over noget lyst i den ene ende og noget mørkt i den anden. Så skal begge ender være tydeligt farvede på samme måde.
        if (RoundCut.Diff(a, b) is var far && far > 40 && (far > 110 || Strong(a) is not { } one || Strong(b) != one)) return null;
        int cr = (((a >> 16) & 255) + ((b >> 16) & 255)) / 2, cg = (((a >> 8) & 255) + ((b >> 8) & 255)) / 2, cb = ((a & 255) + (b & 255)) / 2;
        return Math.Max(cr, Math.Max(cg, cb)) - Math.Min(cr, Math.Min(cg, cb)) >= 38 ? cr << 16 | cg << 8 | cb : null;
    }

    /// <summary>En linje, hvor et hvidt bogstav dækker den ene eller begge ender. Tæt ved kanten skal bjælkens egen farve stadig kunne ses i mindst den ene ende.</summary>
    private static bool Inked(PixelImage img, int l, int r, int y, int color)
    {
        var (left, leftInk) = End(l); var (right, rightInk) = End(r - Edge);
        return (left || leftInk) && (right || rightInk) && (left || right);

        (bool Bar, bool Ink) End(int from)
        {
            bool bar = false, ink = false;
            for (int x = from; x < from + Edge; x++)
            {
                int c = img.Data[y * img.Width + x] & 0xFFFFFF;
                if (RoundCut.Diff(c, color) <= 30) bar = true; else if (Whiter(c)) ink = true;
            }
            return (bar, ink);
        }
        // Hvid skrift gør alle tre farver lysere, og mest den, bjælken har mindst af.
        bool Whiter(int c)
        {
            int r1 = (c >> 16 & 255) - (color >> 16 & 255), g1 = (c >> 8 & 255) - (color >> 8 & 255), b1 = (c & 255) - (color & 255);
            return Math.Min(r1, Math.Min(g1, b1)) >= -12 && Math.Max(r1, Math.Max(g1, b1)) >= 30;
        }
    }
    private const int Edge = 7;

    /// <summary>Hvilken af de tre farver der er stærkest, når den er det tydeligt.</summary>
    private static int? Strong(int c)
    {
        int r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255, most = Math.Max(r, Math.Max(g, b));
        return most - Math.Min(r, Math.Min(g, b)) < 38 ? null : most == b ? 2 : most == g ? 1 : 0;
    }

    internal static int Mean(PixelImage img, int x, int y)
    {
        var p = img[x, y]; var q = img[x + 1, y];
        return (p.R + q.R) / 2 << 16 | (p.G + q.G) / 2 << 8 | (p.B + q.B) / 2;
    }

    private static bool Free(PixelImage img, int l, int r, int y, int color) =>
        (l >= 5 && RoundCut.Diff(img.Data[y * img.Width + l - 5] & 0xFFFFFF, color) > 18) || (r + 4 < img.Width && RoundCut.Diff(img.Data[y * img.Width + r + 4] & 0xFFFFFF, color) > 18);

    /// <summary>En helt klar bjælke har linjer uden bogstaver. De viser, hvor kanterne er. En væg eller himlen kan også have lige kanter, men den er
    /// højere end en bjælke, og den må aldrig få så mange stemmer, at de rigtige beskeder ikke kan nå at indhente den.</summary>
    private void Learn(PixelImage img)
    {
        int w = img.Width; (int L, int R) run = default; int since = 0, last = -9;
        for (int y = 0; y < img.Height; y += 2)
            for (int x = w - 5; x >= w - 40; x--)
            {
                int color = img.Data[y * w + x] & 0xFFFFFF; var p = img[x, y];
                if (Colors.Max(p) - Math.Min(p.R, Math.Min(p.G, p.B)) < 90 || !Same(x - 1) || !Same(x - 9)) continue;
                if (Same(x + 3)) break; // farven fortsætter ud mod kanten, så det er ikke en bjælke
                int left = x; while (left > 0 && Same(left - 1)) left--;
                if (x + 1 - left < MinWidth || left == 0) break;
                var key = (left - w, x + 1 - w); if (key != run || y - last > 2) { Vote(); (run, since) = (key, y); } last = y;
                break;

                bool Same(int at) => at >= 0 && at < w && RoundCut.Diff(img.Data[y * w + at] & 0xFFFFFF, color) <= 22;
            }
        Vote();

        void Vote()
        {
            if (last < 0 || last - since > MaxHeight) return;
            var key = run;
            for (int i = since; i <= last; i += 2)
            {
                int n = _votes[key] = Math.Min(MostVotes, _votes.GetValueOrDefault(key) + 1);
                foreach (var other in _votes.Keys.ToArray()) if (other != key && --_votes[other] <= 0) _votes.Remove(other);
                if (n >= 6 && n >= _votes.GetValueOrDefault((_left, _right)) + 3) (_left, _right) = key;
            }
        }
    }
}
/// <summary>Læser teksten i en bjælke med den tekstgenkendelse, der følger med Windows. Intet sendes nogen steder hen.</summary>
public sealed class BarText
{
    private readonly OcrEngine? _engine = Create();
    public bool Works => _engine is not null;

    private static OcrEngine? Create()
    {
        try
        {
            return OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("en-US")) ?? OcrEngine.TryCreateFromUserProfileLanguages()
                ?? OcrEngine.AvailableRecognizerLanguages.Select(OcrEngine.TryCreateFromLanguage).FirstOrDefault(e => e is not null);
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or TypeLoadException or UnauthorizedAccessException) { return null; }
    }

    /// <param name="scale">Hvor meget teksten forstørres. To forskellige størrelser giver to uafhængige bud på det samme.</param>
    /// <param name="floor">Alt mørkere end det her er bund. Bruges, når skriften er helt hvid, og det bagved skinner igennem.</param>
    public string Read(PixelImage img, Bar bar, int scale = 3, int floor = 0)
    {
        if (_engine is null) return "";
        const int pad = 8; int w = bar.Right - bar.Left, h = bar.Height, bw = (w + 2 * pad) * scale, bh = (h + 2 * pad) * scale;
        // Sort tekst på hvid bund. Hvor hvidt er punktet i forhold til bjælkens egen farve? Så er det lige meget, hvor gennemsigtig den er.
        var ink = new float[(w + 2 * pad) * (h + 2 * pad)]; int stride = w + 2 * pad; float top = 1;
        int low = Low(bar.Color), first = low, last = low;
        // Ligger bjælken over noget uens, har den ikke samme farve i begge ender.
        if (!bar.Even) { int mid = (bar.Top + bar.Bottom) / 2; first = Low(MessageBars.Mean(img, bar.Left + 1, mid)); last = Low(MessageBars.Mean(img, bar.Right - 3, mid)); }
        static int Low(int c) => Math.Min((c >> 16) & 255, Math.Min((c >> 8) & 255, c & 255));
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var p = img[bar.Left + x, bar.Top + y]; float v = floor > 0 ? Math.Clamp((Math.Min(p.R, Math.Min(p.G, p.B)) - floor) * 255f / (225 - floor), 0, 255) : Math.Max(0, Math.Min(p.R, Math.Min(p.G, p.B)) - (first + (last - first) * x / w));
                ink[(y + pad) * stride + x + pad] = v; top = Math.Max(top, v);
            }
        if (top < 40) return "";
        var px = new byte[bw * bh * 4];
        for (int y = 0; y < bh; y++)
            for (int x = 0; x < bw; x++)
            {
                double sx = Math.Clamp((x + 0.5) / scale - 0.5, 0, stride - 1.001), sy = Math.Clamp((y + 0.5) / scale - 0.5, 0, h + 2 * pad - 1.001);
                int x0 = (int)sx, y0 = (int)sy; double fx = sx - x0, fy = sy - y0; int at = y0 * stride + x0;
                double v = (ink[at] * (1 - fx) + ink[at + 1] * fx) * (1 - fy) + (ink[at + stride] * (1 - fx) + ink[at + stride + 1] * fx) * fy;
                byte c = (byte)Math.Clamp(255 - v / top * 255, 0, 255); int o = (y * bw + x) * 4; px[o] = px[o + 1] = px[o + 2] = c; px[o + 3] = 255;
            }
        using var bmp = SoftwareBitmap.CreateCopyFromBuffer(px.AsBuffer(), BitmapPixelFormat.Bgra8, bw, bh, BitmapAlphaMode.Premultiplied);
        try { return string.Join(" ", _engine.RecognizeAsync(bmp).AsTask().GetAwaiter().GetResult().Lines.Select(l => l.Text)); }
        catch (System.Runtime.InteropServices.COMException) { return ""; }
    }
}
