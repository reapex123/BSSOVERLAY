using System;
using D = System.Drawing;

namespace BssOverlay;

/// <summary>Hvilket udsnit af spillets honning- og pollenfelt luppen viser. Alt er i spillets egne pixels.</summary>
public sealed record ZoomSpec(int Width, int Height, int MoveX, int MoveY)
{
    /// <summary>Kun "(+5,853,825/sec)".</summary>
    public static readonly ZoomSpec PerSecond = new(85, 22, -14, 2);
    /// <summary>Hele det aflange felt med navn, tal og pr. sekund.</summary>
    public static readonly ZoomSpec Whole = new(296, 37, 0, 0);

    // Felterne er centreret i spillet: så langt fra midten slutter de til højre, og her er deres midte.
    private const int HoneyRight = -5, PollenRight = 295, Middle = 39;

    public D.Rectangle Area(bool honey, int clientWidth, int clientHeight)
    {
        int width = Math.Min(Width, clientWidth), height = Math.Min(Height, clientHeight);
        int x = clientWidth / 2 + (honey ? HoneyRight : PollenRight) + MoveX - width, y = Middle - height / 2 + MoveY;
        return new D.Rectangle(Math.Clamp(x, 0, clientWidth - width), Math.Clamp(y, 0, clientHeight - height), width, height);
    }
}

/// <summary>Et klippet udsnit af skærmen, klar til at blive vist større.</summary>
public sealed record ZoomPicture(int Width, int Height, int[] Pixels, double Time)
{
    /// <summary>
    /// Gør billedet større og holder kanterne skarpe. Windows' egen forstørrelse giver slørede tal.
    /// Først regnes de nye pixels ud blødt (Lanczos), og derefter strammes kanterne uden at lave lyse skygger om dem.
    /// </summary>
    public int[] Enlarge(int w, int h)
    {
        double scale = w / (double)Width;
        int radius = Math.Max(1, (int)Math.Round(scale * 0.45));
        var (columns, rows) = (Weights(Width, w), Weights(Height, h));
        var planes = new float[3][];
        System.Threading.Tasks.Parallel.For(0, 3, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 3 }, c =>
        {
            int shift = 16 - 8 * c;
            var wide = new float[w * Height];
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < w; x++)
                {
                    var (first, k) = columns[x]; float sum = 0;
                    for (int i = 0; i < k.Length; i++) sum += k[i] * ((Pixels[y * Width + Math.Clamp(first + i, 0, Width - 1)] >> shift) & 255);
                    wide[y * w + x] = sum;
                }
            var v = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                var (first, k) = rows[y];
                for (int i = 0; i < k.Length; i++)
                {
                    int from = Math.Clamp(first + i, 0, Height - 1) * w, to = y * w; float f = k[i];
                    for (int x = 0; x < w; x++) v[to + x] += f * wide[from + x];
                }
            }
            for (int pass = 0; pass < 2; pass++) Sharpen(v, w, h, radius);
            planes[c] = v;
        });
        var result = new int[w * h];
        for (int i = 0; i < result.Length; i++)
            result[i] = (255 << 24) | (Byte(planes[0][i]) << 16) | (Byte(planes[1][i]) << 8) | Byte(planes[2][i]);
        return result;
    }

    private static int Byte(float f) => (int)Math.Clamp(f + 0.5f, 0, 255);

    private static (int First, float[] K)[] Weights(int from, int to)
    {
        var all = new (int, float[])[to];
        double step = from / (double)to;
        for (int i = 0; i < to; i++)
        {
            double at = (i + 0.5) * step - 0.5; int first = (int)Math.Floor(at) - 2;
            var k = new float[6]; double sum = 0;
            for (int j = 0; j < 6; j++) { double d = at - first - j, a = Math.PI * d; k[j] = Math.Abs(d) < 1e-6 ? 1 : Math.Abs(d) >= 3 ? 0 : (float)(3 * Math.Sin(a) * Math.Sin(a / 3) / (a * a)); sum += k[j]; }
            for (int j = 0; j < 6; j++) k[j] /= (float)sum;
            all[i] = (first, k);
        }
        return all;
    }

    /// <summary>Skubber hver pixel væk fra gennemsnittet omkring den, men aldrig længere end den lyseste eller mørkeste nabo.</summary>
    private static void Sharpen(float[] v, int w, int h, int r)
    {
        var (mean, low, high) = (new float[w * h], new float[w * h], new float[w * h]);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float sum = 0, min = float.MaxValue, max = float.MinValue; int a = Math.Max(0, x - r), b = Math.Min(w - 1, x + r);
                for (int i = a; i <= b; i++) { float f = v[y * w + i]; sum += f; if (f < min) min = f; if (f > max) max = f; }
                mean[y * w + x] = sum / (b - a + 1); low[y * w + x] = min; high[y * w + x] = max;
            }
        var result = new float[w * h];
        for (int y = 0; y < h; y++)
        {
            int a = Math.Max(0, y - r), b = Math.Min(h - 1, y + r);
            for (int x = 0; x < w; x++)
            {
                float sum = 0, min = float.MaxValue, max = float.MinValue;
                for (int i = a; i <= b; i++) { int q = i * w + x; sum += mean[q]; if (low[q] < min) min = low[q]; if (high[q] > max) max = high[q]; }
                float now = v[y * w + x];
                result[y * w + x] = Math.Clamp(now + 0.9f * (now - sum / (b - a + 1)), min, max);
            }
        }
        result.CopyTo(v, 0);
    }
}

/// <summary>
/// Boksen med tasten "E" ("Harvest the ...") lægger sig oven på den højre ende af buff-rækken.
/// Så er ikonerne der stadig, de kan bare ikke ses.
/// </summary>
public static class KeyPrompt
{
    private const int Row = 63, KeyWidth = 45, BoxWidth = 352;

    /// <summary>Hvor boksen starter og slutter, eller null.</summary>
    public static (int Left, int Right)? Find(PixelImage img)
    {
        if (img.Height <= Row) return null;
        int run = 0;
        for (int x = img.Width / 5; x < img.Width * 4 / 5; x++)
        {
            run = Colors.Diff(img[x, Row], (238, 238, 242)) <= 4 ? run + 1 : 0;
            if (run == KeyWidth && Colors.Diff(img[x - KeyWidth - 1, Row], (144, 144, 149)) <= 8) return (x - KeyWidth - 4, x - KeyWidth - 4 + BoxWidth);
        }
        return null;
    }
}
