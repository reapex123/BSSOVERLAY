using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace BssOverlay;

/// <summary>
/// AI-opskalering til fire gange størrelsen. Netværket er Real-ESRGANs "realesr-animevideov3" (BSD-3-Clause, Xintao Wang),
/// som er trænet til at gøre tegninger og tekst skarpe. Det regnes her på pc'en; intet sendes nogen steder.
/// </summary>
public static class Upscaler
{
    public const int Scale = 4;
    private const int Features = 64, Middle = 16;

    private static readonly int V = Vector<float>.Count, Block = 2 * V;

    /// <summary>
    /// Et lag: foldning og derefter, hvis Slope findes, en mindre hældning for negative tal.
    /// Vægtene ligger i den rækkefølge, de bruges: blok af udgange, felt i 3×3, indgang, udgang.
    /// </summary>
    private sealed record Layer(int From, int Blocks, float[] Weights, float[] Bias, float[]? Slope, bool Tiled);
    [ThreadStatic] private static float[]? _in, _out; // felterne på 6×6, mens de er regnet om
    private static readonly Lazy<Layer[]> Net = new(Load);
    [ThreadStatic] private static float[]? _a, _b; // hver tråd har sit eget regnepapir

    private static Layer[] Load()
    {
        using var stream = Catalog.IconStream("upscale");
        using var all = new MemoryStream(); stream.CopyTo(all);
        var numbers = MemoryMarshal.Cast<byte, Half>(all.ToArray()).ToArray();
        int at = 0;
        float[] Take(int n) { var f = new float[n]; for (int i = 0; i < n; i++) f[i] = (float)numbers[at++]; return f; }
        var layers = new List<Layer>();
        void Conv(int from, int to, bool slope)
        {
            float[] w = Take(to * from * 9), bias = Take(to); float[]? s = slope ? Take(to) : null;
            int blocks = (to + Block - 1) / Block;
            Array.Resize(ref bias, blocks * Block); if (s is not null) Array.Resize(ref s, blocks * Block);
            if (from % V == 0) { layers.Add(new(from, blocks, Tiles(w, from, to, blocks), bias, s, true)); return; }
            var packed = new float[blocks * 9 * from * Block];
            for (int o = 0; o < to; o++)
                for (int t = 0; t < 9; t++)
                    for (int i = 0; i < from; i++) packed[((o / Block * 9 + t) * from + i) * Block + o % Block] = w[(o * from + i) * 9 + t];
            layers.Add(new(from, blocks, packed, bias, s, false));
        }
        Conv(3, Features, true);
        for (int i = 0; i < Middle; i++) Conv(Features, Features, true);
        Conv(Features, 3 * Scale * Scale, false);
        if (at != numbers.Length) throw new InvalidOperationException("Wrong upscale model");
        return [.. layers];
    }

    // Winograds metode, F(4×4, 3×3): 16 pixels ad gangen regnes om til 36 tal, hvor en foldning kun er ét gangestykke pr. tal.
    // Det giver det samme som at folde direkte, men med en fjerdedel af gangestykkerne.
    private static readonly float[,] G = { { 1 / 4f, 0, 0 }, { -1 / 6f, -1 / 6f, -1 / 6f }, { -1 / 6f, 1 / 6f, -1 / 6f }, { 1 / 24f, 1 / 12f, 1 / 6f }, { 1 / 24f, -1 / 12f, 1 / 6f }, { 0, 0, 1 } };

    /// <summary>Vægtene regnet om til de 36 tal. Rækkefølge: tal, blok af udgange, indgang, udgang.</summary>
    private static float[] Tiles(float[] w, int from, int to, int blocks)
    {
        var packed = new float[36 * blocks * from * Block]; Span<double> half = stackalloc double[18];
        for (int o = 0; o < to; o++)
            for (int i = 0; i < from; i++)
            {
                int at = (o * from + i) * 9;
                for (int r = 0; r < 6; r++) for (int c = 0; c < 3; c++) half[r * 3 + c] = (double)G[r, 0] * w[at + c] + (double)G[r, 1] * w[at + 3 + c] + (double)G[r, 2] * w[at + 6 + c];
                for (int r = 0; r < 6; r++) for (int c = 0; c < 6; c++) packed[(((r * 6 + c) * blocks + o / Block) * from + i) * Block + o % Block] = (float)(half[r * 3] * G[c, 0] + half[r * 3 + 1] * G[c, 1] + half[r * 3 + 2] * G[c, 2]);
            }
        return packed;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void FoldTiles(Layer layer, float[] from, float[] to, int step, int wide, int w, int h, int stride)
    {
        int across = (w + 3) / 4, inputs = layer.From, v = V, blocks = layer.Blocks;
        if (_in is null || _in.Length < 36 * across * inputs) _in = new float[36 * across * inputs];
        if (_out is null || _out.Length < 36 * across * wide) _out = new float[36 * across * wide];
        ref float mid = ref _in[0]; ref float done = ref _out[0]; ref float weights = ref layer.Weights[0]; ref float bias = ref layer.Bias[0];
        ref float slope = ref (layer.Slope is null ? ref bias : ref layer.Slope[0]); bool bend = layer.Slope is not null;
        Span<Vector<float>> t = stackalloc Vector<float>[36]; var two = new Vector<float>(2); var four = new Vector<float>(4); var five = new Vector<float>(5); var eight = new Vector<float>(8);
        int plane = across * inputs, planeOut = across * wide, line = stride * step;
        for (int top = 0; top < h; top += 4)
        {
            // 1. Hvert felt på 6×6 pixels regnes om.
            for (int tile = 0; tile < across; tile++)
                for (int c = 0; c < inputs; c += v)
                {
                    ref float corner = ref from[(top * stride + tile * 4) * step + c];
                    for (int x = 0; x < 6; x++)
                    {
                        ref float a = ref Unsafe.Add(ref corner, x * step);
                        Vector<float> d0 = Vector.LoadUnsafe(ref a), d1 = Vector.LoadUnsafe(ref a, (nuint)line), d2 = Vector.LoadUnsafe(ref a, (nuint)(2 * line)), d3 = Vector.LoadUnsafe(ref a, (nuint)(3 * line)), d4 = Vector.LoadUnsafe(ref a, (nuint)(4 * line)), d5 = Vector.LoadUnsafe(ref a, (nuint)(5 * line));
                        Vector<float> e = d4 - four * d2, f = d3 - four * d1, g = d4 - d2, k = two * (d3 - d1);
                        t[x] = four * d0 - five * d2 + d4; t[6 + x] = e + f; t[12 + x] = e - f; t[18 + x] = g + k; t[24 + x] = g - k; t[30 + x] = four * d1 - five * d3 + d5;
                    }
                    ref float put = ref Unsafe.Add(ref mid, tile * inputs + c);
                    for (int y = 0; y < 6; y++)
                    {
                        Vector<float> d0 = t[y * 6], d1 = t[y * 6 + 1], d2 = t[y * 6 + 2], d3 = t[y * 6 + 3], d4 = t[y * 6 + 4], d5 = t[y * 6 + 5];
                        Vector<float> e = d4 - four * d2, f = d3 - four * d1, g = d4 - d2, k = two * (d3 - d1); int p = y * 6 * plane;
                        (four * d0 - five * d2 + d4).StoreUnsafe(ref put, (nuint)p); (e + f).StoreUnsafe(ref put, (nuint)(p + plane)); (e - f).StoreUnsafe(ref put, (nuint)(p + 2 * plane));
                        (g + k).StoreUnsafe(ref put, (nuint)(p + 3 * plane)); (g - k).StoreUnsafe(ref put, (nuint)(p + 4 * plane)); (four * d1 - five * d3 + d5).StoreUnsafe(ref put, (nuint)(p + 5 * plane));
                    }
                }
            // 2. Gangestykkerne: fire felter og to blokke udgange ad gangen.
            for (int n = 0; n < 36; n++)
                for (int block = 0; block < blocks; block++)
                {
                    ref float w0 = ref Unsafe.Add(ref weights, (n * blocks + block) * inputs * Block); int tile = 0;
                    for (; tile <= across - 4; tile += 4)
                    {
                        ref float i = ref Unsafe.Add(ref mid, n * plane + tile * inputs); ref float k = ref w0;
                        Vector<float> p0 = default, p1 = default, q0 = default, q1 = default, r0 = default, r1 = default, u0 = default, u1 = default;
                        for (int c = 0; c < inputs; c++)
                        {
                            var m0 = Vector.LoadUnsafe(ref k); var m1 = Vector.LoadUnsafe(ref k, (nuint)v);
                            var f = new Vector<float>(Unsafe.Add(ref i, c)); p0 = Vector.MultiplyAddEstimate(f, m0, p0); p1 = Vector.MultiplyAddEstimate(f, m1, p1);
                            f = new Vector<float>(Unsafe.Add(ref i, c + inputs)); q0 = Vector.MultiplyAddEstimate(f, m0, q0); q1 = Vector.MultiplyAddEstimate(f, m1, q1);
                            f = new Vector<float>(Unsafe.Add(ref i, c + 2 * inputs)); r0 = Vector.MultiplyAddEstimate(f, m0, r0); r1 = Vector.MultiplyAddEstimate(f, m1, r1);
                            f = new Vector<float>(Unsafe.Add(ref i, c + 3 * inputs)); u0 = Vector.MultiplyAddEstimate(f, m0, u0); u1 = Vector.MultiplyAddEstimate(f, m1, u1);
                            k = ref Unsafe.Add(ref k, 2 * v);
                        }
                        ref float o = ref Unsafe.Add(ref done, n * planeOut + tile * wide + block * Block);
                        p0.StoreUnsafe(ref o); p1.StoreUnsafe(ref o, (nuint)v); q0.StoreUnsafe(ref o, (nuint)wide); q1.StoreUnsafe(ref o, (nuint)(wide + v));
                        r0.StoreUnsafe(ref o, (nuint)(2 * wide)); r1.StoreUnsafe(ref o, (nuint)(2 * wide + v)); u0.StoreUnsafe(ref o, (nuint)(3 * wide)); u1.StoreUnsafe(ref o, (nuint)(3 * wide + v));
                    }
                    for (; tile < across; tile++)
                    {
                        ref float i = ref Unsafe.Add(ref mid, n * plane + tile * inputs); ref float k = ref w0; Vector<float> p0 = default, p1 = default;
                        for (int c = 0; c < inputs; c++)
                        {
                            var f = new Vector<float>(Unsafe.Add(ref i, c));
                            p0 = Vector.MultiplyAddEstimate(f, Vector.LoadUnsafe(ref k), p0); p1 = Vector.MultiplyAddEstimate(f, Vector.LoadUnsafe(ref k, (nuint)v), p1); k = ref Unsafe.Add(ref k, 2 * v);
                        }
                        ref float o = ref Unsafe.Add(ref done, n * planeOut + tile * wide + block * Block); p0.StoreUnsafe(ref o); p1.StoreUnsafe(ref o, (nuint)v);
                    }
                }
            // 3. Tilbage til pixels. Det, der ligger uden for billedet, skrives ikke, for dér skal der være tomt.
            int rows = Math.Min(4, h - top);
            for (int tile = 0; tile < across; tile++)
            {
                int columns = Math.Min(4, w - tile * 4);
                for (int c = 0; c < wide; c += v)
                {
                    ref float get = ref Unsafe.Add(ref done, tile * wide + c);
                    for (int x = 0; x < 6; x++)
                    {
                        Vector<float> d0 = At(ref get, x), d1 = At(ref get, 6 + x), d2 = At(ref get, 12 + x), d3 = At(ref get, 18 + x), d4 = At(ref get, 24 + x), d5 = At(ref get, 30 + x);
                        Vector<float> a = d1 + d2, b = d1 - d2, e = d3 + d4, f = d3 - d4;
                        t[x] = d0 + a + e; t[6 + x] = b + two * f; t[12 + x] = a + four * e; t[18 + x] = b + eight * f + d5;
                    }
                    var add = Vector.LoadUnsafe(ref bias, (nuint)c); var less = Vector.LoadUnsafe(ref slope, (nuint)c);
                    for (int y = 0; y < rows; y++)
                    {
                        Vector<float> d0 = t[y * 6], d1 = t[y * 6 + 1], d2 = t[y * 6 + 2], d3 = t[y * 6 + 3], d4 = t[y * 6 + 4], d5 = t[y * 6 + 5];
                        Vector<float> a = d1 + d2, b = d1 - d2, e = d3 + d4, f = d3 - d4;
                        ref float o = ref to[((top + y + 1) * stride + tile * 4 + 1) * wide + c];
                        Put(ref o, d0 + a + e + add, less);
                        if (columns > 1) Put(ref Unsafe.Add(ref o, wide), b + two * f + add, less);
                        if (columns > 2) Put(ref Unsafe.Add(ref o, 2 * wide), a + four * e + add, less);
                        if (columns > 3) Put(ref Unsafe.Add(ref o, 3 * wide), b + eight * f + d5 + add, less);
                    }
                }
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)] Vector<float> At(ref float get, int n) => Vector.LoadUnsafe(ref get, (nuint)(n * planeOut));
        [MethodImpl(MethodImplOptions.AggressiveInlining)] void Put(ref float at, Vector<float> a, Vector<float> less) => (bend ? Vector.ConditionalSelect(Vector.LessThan(a, Vector<float>.Zero), a * less, a) : a).StoreUnsafe(ref at);
    }

    /// <summary>Regnes på den tråd, der kalder.</summary>
    public static int[] Enlarge(int[] pixels, int w, int h)
    {
        {
            int stride = (w + 3) / 4 * 4 + 2, size = stride * ((h + 3) / 4 * 4 + 2) * Math.Max(Features, 3 * Scale * Scale + Block); // en tom kant hele vejen rundt
            if (_a is null || _b is null || _a.Length < size) { _a = new float[size]; _b = new float[size]; }
            Array.Clear(_a, 0, size); Array.Clear(_b, 0, size);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int p = pixels[y * w + x], to = ((y + 1) * stride + x + 1) * 3;
                    _a[to] = ((p >> 16) & 255) / 255f; _a[to + 1] = ((p >> 8) & 255) / 255f; _a[to + 2] = (p & 255) / 255f;
                }
            var (now, next) = (_a, _b); int step = 3, round = 0;
            foreach (var layer in Net.Value)
            {
                int wide = layer.Blocks * Block;
                // Første lag har tre tal pr. pixel og de andre flere, så kanten skal være tom i den nye opdeling.
                if (round++ == 1) Array.Clear(next, 0, size);
                if (layer.Tiled) FoldTiles(layer, now, next, step, wide, w, h, stride); else Fold(layer, now, next, step, wide, w, h, stride);
                (now, next) = (next, now); step = wide;
            }

            int bw = w * Scale; var result = new int[bw * h * Scale];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int from = ((y + 1) * stride + x + 1) * step, p = pixels[y * w + x];
                    float r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
                    for (int part = 0; part < Scale * Scale; part++)
                        result[(y * Scale + part / Scale) * bw + x * Scale + part % Scale] = (255 << 24) | (Tone(now[from + part], r) << 16) | (Tone(now[from + Scale * Scale + part], g) << 8) | Tone(now[from + 2 * Scale * Scale + part], b);
                }
            return result;
        }
        static int Tone(float add, float was) => (int)Math.Clamp(add * 255 + was + 0.5f, 0, 255);
    }

    /// <summary>Én foldning. Fire pixels og to blokke udgange ad gangen, så regnestykket bliver i processorens egne pladser.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void Fold(Layer layer, float[] from, float[] to, int step, int wide, int w, int h, int stride)
    {
        Span<int> spots = stackalloc int[9];
        for (int t = 0; t < 9; t++) spots[t] = ((t / 3 - 1) * stride + t % 3 - 1) * step;
        int inputs = layer.From, v = V, part = 9 * inputs * Block;
        for (int block = 0; block < layer.Blocks; block++)
        {
            ref float weights = ref layer.Weights[block * part];
            Vector<float> b0 = new(layer.Bias, block * Block), b1 = new(layer.Bias, block * Block + v);
            Vector<float> k0 = Vector<float>.One, k1 = k0;
            if (layer.Slope is { } s) { k0 = new(s, block * Block); k1 = new(s, block * Block + v); }
            for (int y = 1; y <= h; y++)
            {
                int x = 1;
                for (; x <= w - 3; x += 4)
                {
                    Vector<float> p0 = b0, p1 = b1, q0 = b0, q1 = b1, r0 = b0, r1 = b1, u0 = b0, u1 = b1;
                    ref float k = ref weights;
                    for (int t = 0; t < 9; t++)
                    {
                        ref float i = ref from[(y * stride + x) * step + spots[t]];
                        for (int c = 0; c < inputs; c++)
                        {
                            var m0 = Vector.LoadUnsafe(ref k); var m1 = Vector.LoadUnsafe(ref k, (nuint)v);
                            var f = new Vector<float>(Unsafe.Add(ref i, c)); p0 = Vector.MultiplyAddEstimate(f, m0, p0); p1 = Vector.MultiplyAddEstimate(f, m1, p1);
                            f = new Vector<float>(Unsafe.Add(ref i, c + step)); q0 = Vector.MultiplyAddEstimate(f, m0, q0); q1 = Vector.MultiplyAddEstimate(f, m1, q1);
                            f = new Vector<float>(Unsafe.Add(ref i, c + 2 * step)); r0 = Vector.MultiplyAddEstimate(f, m0, r0); r1 = Vector.MultiplyAddEstimate(f, m1, r1);
                            f = new Vector<float>(Unsafe.Add(ref i, c + 3 * step)); u0 = Vector.MultiplyAddEstimate(f, m0, u0); u1 = Vector.MultiplyAddEstimate(f, m1, u1);
                            k = ref Unsafe.Add(ref k, 2 * v);
                        }
                    }
                    ref float o = ref to[(y * stride + x) * wide + block * Block];
                    Put(ref o, p0, p1); Put(ref Unsafe.Add(ref o, wide), q0, q1); Put(ref Unsafe.Add(ref o, 2 * wide), r0, r1); Put(ref Unsafe.Add(ref o, 3 * wide), u0, u1);
                }
                for (; x <= w; x++)
                {
                    Vector<float> p0 = b0, p1 = b1;
                    ref float k = ref weights;
                    for (int t = 0; t < 9; t++)
                    {
                        ref float i = ref from[(y * stride + x) * step + spots[t]];
                        for (int c = 0; c < inputs; c++)
                        {
                            var f = new Vector<float>(Unsafe.Add(ref i, c));
                            p0 = Vector.MultiplyAddEstimate(f, Vector.LoadUnsafe(ref k), p0); p1 = Vector.MultiplyAddEstimate(f, Vector.LoadUnsafe(ref k, (nuint)v), p1);
                            k = ref Unsafe.Add(ref k, 2 * v);
                        }
                    }
                    Put(ref to[(y * stride + x) * wide + block * Block], p0, p1);
                }
            }
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            void Put(ref float at, Vector<float> a, Vector<float> b)
            {
                Vector.ConditionalSelect(Vector.LessThan(a, Vector<float>.Zero), a * k0, a).StoreUnsafe(ref at);
                Vector.ConditionalSelect(Vector.LessThan(b, Vector<float>.Zero), b * k1, b).StoreUnsafe(ref at, (nuint)v);
            }
        }
    }
}

/// <summary>Forstørrelse regnes her, én ting ad gangen på en tråd, som viger for spillet. De små cirkler og ikoner har deres egen, så de aldrig skal vente på honning og pollen.</summary>
public sealed class QuietWorker
{
    public static readonly QuietWorker Small = new(), Fields = new();
    private readonly Queue<Action> _jobs = new();
    private bool _started;

    public Task<T> Run<T>(Func<T> job)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_jobs)
        {
            if (!_started) { _started = true; new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Upscaler" }.Start(); }
            _jobs.Enqueue(() => { try { done.SetResult(job()); } catch (Exception e) { done.SetException(e); } });
            Monitor.Pulse(_jobs);
        }
        return done.Task;
    }

    private void Loop()
    {
        ScreenGrab.Named(this == Small ? "AI små" : "AI felter");
        while (true)
        {
            Action job;
            lock (_jobs) { while (_jobs.Count == 0) Monitor.Wait(_jobs); job = _jobs.Dequeue(); }
            job();
        }
    }
}

/// <summary>
/// Husker det skarpe billede af et felt og regner kun de kolonner om, hvor der er sket noget. I honning og pollen er det normalt kun de sidste cifre.
/// </summary>
public sealed class LiveSharpener
{
    private const int Around = 10, Paste = 4; // AI'en ser også på naboerne, så de skal med ind, men kun det midterste bruges
    private int[] _used = [], _sharp = [];
    private int _w, _h;

    /// <summary>Hvor stor en del af feltet, der blev regnet sidst (til måling).</summary>
    public double Share { get; private set; }

    public int[] Update(ZoomPicture p)
    {
        const int k = Upscaler.Scale;
        if (_w != p.Width || _h != p.Height)
        {
            (_w, _h) = (p.Width, p.Height); _used = [.. p.Pixels]; Share = 1;
            return _sharp = Upscaler.Enlarge(p.Pixels, _w, _h);
        }
        int done = 0;
        for (int x = 0; x < _w; x++)
        {
            if (!Changed(x)) continue;
            int last = x; // saml ændringer, der ligger tæt
            for (int i = x + 1; i < _w && i <= last + 2 * Around; i++) if (Changed(i)) last = i;
            int left = Math.Max(0, x - Around), right = Math.Min(_w, last + 1 + Around), from = Math.Max(0, x - Paste), to = Math.Min(_w, last + 1 + Paste), width = right - left;
            var part = new int[width * _h];
            for (int y = 0; y < _h; y++) Array.Copy(p.Pixels, y * _w + left, part, y * width, width);
            var big = Upscaler.Enlarge(part, width, _h); done += width;
            for (int y = 0; y < _h * k; y++) Array.Copy(big, y * width * k + (from - left) * k, _sharp, y * _w * k + from * k, (to - from) * k);
            for (int y = 0; y < _h; y++) Array.Copy(p.Pixels, y * _w + from, _used, y * _w + from, to - from);
            x = to - 1;
        }
        Share = done / (double)_w;
        return _sharp;

        bool Changed(int x)
        {
            for (int y = 0, i = x; y < _h; y++, i += _w) if (RoundCut.Diff(p.Pixels[i], _used[i]) > 36) return true;
            return false;
        }
    }
}

/// <summary>Klipper en rund tæller fri af spillet bagved: kun cirklen og tallet bliver tilbage.</summary>
public static class RoundCut
{
    /// <summary>Cirklens midte og radius inde i udsnittet (<see cref="CounterRow.Area"/>), i spillets pixels. Målt på 16 optagelser.</summary>
    private const double CenterX = 20.0, CenterY = 20.25, Radius = 17.5, Outline = 1.45;
    /// <summary>Tallet slutter altid her. Alt længere til højre er spillet.</summary>
    private const int NumberEnds = 39;

    internal static int Diff(int p, int q) => p == q ? 0 : Math.Abs((p & 255) - (q & 255)) + Math.Abs(((p >> 8) & 255) - ((q >> 8) & 255)) + Math.Abs(((p >> 16) & 255) - ((q >> 16) & 255));

    /// <summary>Tallet på cirklen, eller null, når det ikke kan læses sikkert.</summary>
    public static int? Number(ZoomPicture p) => CircleDigits.Read(PixelImage.Of(p.Width, p.Height, p.Pixels), 3, 3);

    /// <summary>Er der sket noget inde i cirklen? Spillet bagved bevæger sig hele tiden, men det bliver jo klippet væk.</summary>
    public static bool Changed(ZoomPicture a, ZoomPicture b)
    {
        int n = 0;
        for (int y = 3; y < a.Height - 3; y++)
            for (int x = 3; x < a.Width - 3; x++)
            {
                double dx = x + 0.5 - CenterX, dy = y + 0.5 - CenterY;
                if (dx * dx + dy * dy < (Radius - 1) * (Radius - 1) && Diff(a.Pixels[y * a.Width + x], b.Pixels[y * a.Width + x]) > 45 && ++n >= 3) return true;
            }
        return false;
    }

    /// <param name="big">Udsnittet i fire gange størrelsen. Bliver gennemsigtigt uden for cirklen og tallet.</param>
    public static void Apply(ZoomPicture small, int[] big, int scale)
    {
        // Tallet stikker lidt ud over cirklen nederst til højre. Det skal med i sin helhed, med den sorte kant.
        // Det er kun tallets egne pixels, der må stikke ud. Ellers kommer der bidder af spillet med, fx en hvid blomst lige ved siden af.
        var digits = new List<(double X, double Y)>(); var ink = new List<(int X, int Y)>(); var img = PixelImage.Of(small.Width, small.Height, small.Pixels);
        if (CircleDigits.Read(img, 3, 3, ink) is not null) foreach (var (x, y) in ink) digits.Add((x + 0.5, y + 0.5));
        else
            foreach (var g in DigitReader.Glyphs(img, 9, 19, small.Width - 9, small.Height - 19))
                if (g.Height is >= 10 and <= 14 && g.Width is >= 2 and <= 11 && 9 + g.Left + g.Width <= NumberEnds)
                    for (int y = 0; y < g.Height; y++)
                        for (int x = 0; x < g.Width; x++)
                            if (g.Pixels[x, y] > 0) digits.Add((9 + g.Left + x + 0.5, 19 + g.Top + y + 0.5));
        int w = small.Width * scale, h = small.Height * scale;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double px = (x + 0.5) / scale, py = (y + 0.5) / scale;
                double alpha = Edge(Math.Sqrt((px - CenterX) * (px - CenterX) + (py - CenterY) * (py - CenterY)) - Radius);
                if (alpha < 1)
                    foreach (var (dx, dy) in digits)
                    {
                        double ax = Math.Max(0, Math.Abs(px - dx) - 0.5), ay = Math.Max(0, Math.Abs(py - dy) - 0.5);
                        if (ax > 2.5 || ay > 2.5) continue;
                        alpha = Math.Max(alpha, Edge(Math.Sqrt(ax * ax + ay * ay) - Outline));
                    }
                if (alpha >= 1) continue;
                int p = big[y * w + x];
                big[y * w + x] = ((int)(255 * alpha) << 24) | ((int)(((p >> 16) & 255) * alpha) << 16) | ((int)(((p >> 8) & 255) * alpha) << 8) | (int)((p & 255) * alpha);
            }
        double Edge(double outside) => Math.Clamp(0.5 - outside * scale / 1.6, 0, 1);
    }
}
