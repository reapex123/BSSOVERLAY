using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.Intrinsics;
using D = System.Drawing;

namespace BssOverlay;

/// <summary>
/// Ét fund af et ikon. Hvor meget farve der er tilbage, kendes kun som et interval (Low-High, 0-1), fordi dele af
/// ikonets tegning (fx armene på Red Boost) kan dække det sted, hvor farven stopper.
/// </summary>
/// <param name="Stacks">null hvis tallet ikke kunne læses sikkert.</param>
/// <param name="IconSize">Normalt 38. Spillet lader ikonet hoppe i størrelse, hver gang buffen fornyes.</param>
public sealed record BuffReading(int X, int Y, double Low, double High, int? Stacks, double Score, int IconSize)
{
    public double Fill => (Low + High) / 2;
    public bool NearlyEmpty => High * BuffTemplate.Size < 2.5;
    public bool Popping => Math.Abs(IconSize - BuffTemplate.Size) >= 2;
}
/// <summary>Et punkt i et ikon og den farve, det skal have.</summary>
internal readonly record struct IconPoint(int X, int Y, int R, int G, int B)
{
    public int Diff((int R, int G, int B) p) => Colors.Diff(p, (R, G, B));
}

internal static class Colors
{
    public static int Diff((int R, int G, int B) a, (int R, int G, int B) b) =>
        Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));
    public static int Max((int R, int G, int B) p) => Math.Max(p.R, Math.Max(p.G, p.B));
}

/// <summary>Kender ét buff-ikon på dets tegning og måler, hvor langt farven er tømt.</summary>
public sealed class BuffTemplate
{
    public const int Size = 38;
    private const int DigitTop = 21, DigitLeft = 8;

    private readonly IconPoint[] _drawing; // ikonets tegning: samme farve hele tiden
    private readonly IconPoint[] _probe;   // få, spredte punkter til hurtig sortering
    private readonly int[][] _background;  // kolonner med ren baggrund, pr. række
    private readonly bool _darkDrawing;
    private readonly PixelImage _icon;
    public BuffDef Def { get; }

    public BuffTemplate(BuffDef def)
    {
        Def = def;
        var icon = _icon = Catalog.IconPixels(def.Id);
        List<IconPoint> drawing = [], thin = [];
        _background = new int[Size][];
        for (int y = 0; y < Size; y++)
        {
            var bg = new List<int>();
            for (int x = 1; x < Size - 1; x++)
            {
                if (y >= DigitTop && x >= DigitLeft && def.HasDigits) continue; // her kan der stå et tal
                var p = icon[x, y];
                if (def.Face)
                {
                    if (y == 0 || y == Size - 1) continue;
                    drawing.Add(new IconPoint(x, y, p.R, p.G, p.B));
                    if (Colors.Max(p) > (Colors.Max(def.Color) < 130 ? 70 : 90)) bg.Add(x); // Black Bear er mørk i forvejen
                    continue;
                }
                int d = Colors.Diff(p, def.Color);
                int near = def.Gradient ? 34 : def.Tolerance;
                if (d <= near) { if (Clear(icon, x, y, def.Color, near)) bg.Add(x); }
                else if (d >= def.DrawMin && y > 0 && y < Size - 1) (Flat(icon, x, y) ? drawing : thin).Add(new IconPoint(x, y, p.R, p.G, p.B));
            }
            _background[y] = bg.ToArray();
        }
        // Meget tynde tegninger (fx isbjørnens øjne) består næsten kun af kanter. Så må kanterne bruges.
        if (drawing.Count < 60) drawing.AddRange(thin);
        _drawing = drawing.ToArray();
        int Middle(Func<IconPoint, int> part) => _drawing.Select(part).Order().ElementAt(_drawing.Length / 2);
        _tone = (Middle(p => p.R), Middle(p => p.G), Middle(p => p.B));
        _probe = Enumerable.Range(0, 14).Select(i => _drawing[(int)((i + 0.5) * _drawing.Length / 14)]).ToArray();
        _darkDrawing = _drawing.Average(p => Colors.Max((p.R, p.G, p.B))) < 70;
    }

    /// <summary>Tegningens mest almindelige farve.</summary>
    private readonly (int R, int G, int B) _tone;

    /// <summary>Farven, et punkt har, når dets række ikke er tømt endnu.</summary>
    private (int R, int G, int B) FullColor(int x, int y) => Def.Face || Def.Gradient ? _icon[x, y] : Def.Color;

    private static bool Clear(PixelImage icon, int x, int y, (int R, int G, int B) color, int tolerance) =>
        Colors.Diff(icon[x - 1, y], color) <= tolerance && Colors.Diff(icon[x + 1, y], color) <= tolerance &&
        (y == 0 || Colors.Diff(icon[x, y - 1], color) <= tolerance) && (y == Size - 1 || Colors.Diff(icon[x, y + 1], color) <= tolerance);

    // Kanter er udviskede og flytter sig en halv pixel, så de tæller ikke med.
    private static bool Flat(PixelImage icon, int x, int y)
    {
        var p = icon[x, y];
        return Colors.Diff(p, icon[x - 1, y]) < 45 && Colors.Diff(p, icon[x + 1, y]) < 45 &&
               Colors.Diff(p, icon[x, y - 1]) < 45 && Colors.Diff(p, icon[x, y + 1]) < 45;
    }

    private static readonly int[][] Map = Enumerable.Range(0, 64).Select(size => Enumerable.Range(0, Size).Select(i => (int)((i + 0.5) * (size / (double)Size))).ToArray()).ToArray();

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static bool Off(in IconPoint p, int pixel, int limit) =>
        Math.Abs(((pixel >> 16) & 255) - p.R) > limit || Math.Abs(((pixel >> 8) & 255) - p.G) > limit || Math.Abs((pixel & 255) - p.B) > limit;

    private const int MostMisses = 5;
    private int[] _offsets = []; private int _offsetSize, _offsetWidth;

    /// <summary>
    /// Hvilke af de otte steder (x, y), (x+1, y) ... kan være ikonet? Bit for bit, hvor 1 er måske. Det er den samme hurtige sortering
    /// som i <see cref="Match"/>, men for otte steder på én gang, og næsten alle steder falder fra her.
    /// </summary>
    public uint Maybe(PixelImage img, int x, int y, int size)
    {
        int width = img.Width; var data = img.Data;
        if (_offsetSize != size || _offsetWidth != width)
        {
            var map = Map[size]; _offsets = [.. _probe.Select(p => map[p.Y] * width + map[p.X])]; (_offsetSize, _offsetWidth) = (size, width);
        }
        int start = y * width + x;
        if (!Vector256.IsHardwareAccelerated || start + size * width + 8 > data.Length) return 0xFF;
        ref int from = ref data[start];
        var limit = Vector256.Create((255 << 24) | (Def.DrawTolerance + 4) * 0x010101).AsByte();
        var hits = Vector256<int>.Zero; int left = _probe.Length;
        for (int i = 0; i < _offsets.Length; i++)
        {
            var seen = Vector256.LoadUnsafe(ref from, (nuint)_offsets[i]).AsByte(); var want = Vector256.Create(_probe[i].R << 16 | _probe[i].G << 8 | _probe[i].B).AsByte();
            var diff = Vector256.Max(seen, want) - Vector256.Min(seen, want);
            hits -= Vector256.Equals(Vector256.Equals(Vector256.Max(diff, limit), limit).AsInt32(), Vector256<int>.AllBitsSet); // -(-1) for hvert punkt, der passer
            // Så mange skal passe til sidst. Kan ingen af de otte nå det, er der ingen grund til at fortsætte.
            if (--left < _probe.Length - 5 && Vector256.LessThanAll(hits + Vector256.Create(left), Vector256.Create(_probe.Length - MostMisses))) return 0;
        }
        return Vector256.GreaterThanOrEqual(hits, Vector256.Create(_probe.Length - MostMisses)).ExtractMostSignificantBits();
    }

    /// <summary>Er ikonet her, i den givne størrelse, med øverste venstre hjørne i (x, y)?</summary>
    /// <param name="minScore">Hvor stor en del af tegningen der skal passe.</param>
    public BuffReading? Match(PixelImage img, int x, int y, int size, double minScore)
    {
        // Hvor hvert af ikonets punkter ligger i billedet. Det er ens for alle steder, så det regnes kun ud én gang pr. størrelse.
        int[] map = Map[size]; var data = img.Data; int width = img.Width, start = y * width + x;

        int miss = 0, most = minScore < 0.8 ? MostMisses : 3, far = Def.DrawTolerance + 4;
        foreach (var p in _probe)
            if (Off(p, data[start + map[p.Y] * width + map[p.X]], far) && ++miss > most) return null;

        int hit = 0;
        foreach (var p in _drawing) if (!Off(p, data[start + map[p.Y] * width + map[p.X]], Def.DrawTolerance)) hit++;
        double drawingScore = hit / (double)_drawing.Length;
        if (drawingScore < minScore) return null;
        Span<int> mapX = stackalloc int[Size], mapY = stackalloc int[Size];
        for (int i = 0; i < Size; i++) { mapX[i] = x + map[i]; mapY[i] = y + map[i]; }
        if (Def.Sticker)
        {
            // En blå tegning ligner himlen. Er der den samme farve uden om den, er det bare himmel eller vand.
            if (Def.Grey && (drawingScore < 0.94 || !IsGrey(img, mapX, mapY, tone: _tone))) return null;
            if (Def.Pale)
            {
                int same = 0, spots = 0;
                for (int r = 1; r < Size - 1; r++)
                    foreach (int c in _background[r]) { spots++; if (Colors.Diff(img[mapX[c], mapY[r]], _tone) < 46) same++; }
                return same > spots * 0.25 ? null : new BuffReading(x, y, 1, 1, null, drawingScore, size);
            }
            // Uden om stjernen må der ikke være rødt. Ellers er det bare en rød flade.
            int red = 0, around = 0;
            for (int r = 1; r < Size - 1; r++)
                foreach (int c in _background[r]) { var p = img[mapX[c], mapY[r]]; around++; if (p.R - (p.G + p.B) / 2 > 90) red++; }
            return red > around * 0.25 ? null : new BuffReading(x, y, 1, 1, null, drawingScore, size);
        }
        if (!HasFrame(img, x, y, size)) return null;

        // Gå nedefra og op og find, hvor den fulde farve stopper. Rækker uden nok ren baggrund kan ikke afgøre det.
        int full = Size, dim = -1, misses = 0; // full = øverste sikre fulde række, dim = første sikre tømte række over den
        for (int r = Size - 2; r >= 0; r--)
        {
            if (_background[r].Length < 3) continue;
            int ok = 0;
            foreach (int c in _background[r]) if (Colors.Diff(img[mapX[c], mapY[r]], FullColor(c, r)) <= Def.Tolerance) ok++;
            if (ok >= _background[r].Length * 0.6) { full = r; dim = -1; misses = 0; }
            else { if (++misses == 1) dim = r; if (misses == 2) break; }
        }
        if (full == Size && (!Def.Face || size == Size)) return null; // ingen farve tilbage: enten løbet ud eller slet ikke et ikon
        double low = Size - full, high = dim < 0 ? Size : Size - dim - 1;
        if (dim < 0 && full <= 2) low = Size;
        // Et bjørneikon, der hopper, er lige taget. De små farveforskelle kan ikke måles, når billedet er skaleret.
        // Men er billedet mørkt, er det en bjørn på vej ud, som rækken bare er ved at skubbe rundt med.
        if (Def.Face && size != Size)
        {
            double darker = 0; int count = 0;
            for (int r = 2; r < Size - 2; r++)
                foreach (int c in _background[r]) { darker += _icon[c, r].G - img[mapX[c], mapY[r]].G; count++; }
            if (darker / count > 4) return null;
            low = high = Size;
        }

        int all = 0, good = 0, dimAll = 0, dimClear = 0;
        for (int r = 1; r < Size - 1; r++)
            foreach (int c in _background[r])
            {
                var p = img[mapX[c], mapY[r]];
                if (r >= full) { all++; if (Colors.Diff(p, FullColor(c, r)) <= 40) good++; }
                else if (r < dim) { dimAll++; if (Colors.Max(p) > 50) dimClear++; }
            }
        double bgScore = all == 0 ? 1 : good / (double)all;
        if (bgScore < minScore - 0.03) return null;
        // En sort tegning på sort baggrund er ikke et ikon: den tømte del skal kunne skelnes fra tegningen.
        if (_darkDrawing && dimAll > 20 && dimClear < dimAll * 0.6 && low < 8) return null;
        if (high < 2.5 && drawingScore < 0.94) return null;

        return new BuffReading(x, y, low / Size, high / Size, null, drawingScore * 0.6 + bgScore * 0.4, size);
    }

    /// <summary>Bladene er helt grå. Både tegningen og det lige uden om skal være næsten uden farve, og de to skal være tydeligt forskellige.</summary>
    private bool IsGrey(PixelImage img, Span<int> mapX, Span<int> mapY, (int R, int G, int B) tone)
    {
        int coloured = 0; foreach (var p in _drawing) { var q = img[mapX[p.X], mapY[p.Y]]; if (Colors.Max(q) - Math.Min(q.R, Math.Min(q.G, q.B)) > 26) coloured++; }
        if (coloured > _drawing.Length * 0.12) return false;
        int strong = 0, near = 0, spots = 0;
        for (int r = 3; r < Size - 1; r++) foreach (int c in _background[r]) { var q = img[mapX[c], mapY[r]]; spots++; if (Colors.Max(q) - Math.Min(q.R, Math.Min(q.G, q.B)) > 75) strong++; if (Colors.Diff(q, tone) < 34) near++; }
        return strong < spots * 0.25 && near < spots * 0.1;
    }

    public int? ReadStacks(PixelImage img, BuffReading r)
    {
        if (Def.MaxStacks <= 1) return 1;
        double k = r.IconSize / (double)Size; bool pale = Def.Sticker && Def.Pale;
        int dx = (int)(DigitLeft * k), dy = (int)(DigitTop * k);
        var (found, value) = DigitReader.Read(img, r.X + dx, r.Y + dy, r.IconSize - dx, r.IconSize - dy, k, white: pale);
        // Tal over 99 skrives med mindre skrift, så de kan være der.
        if (value is null && Def.MaxStacks > 99) (_, value) = DigitReader.Read(img, r.X + dx, r.Y + dy, r.IconSize - dx, r.IconSize - dy, k * 0.8, 3, white: pale);
        // Gummyball går til x1000, og det tal er endnu lidt mindre.
        if (value is null && Def.MaxStacks > 999) foreach (double part in new[] { 0.8, 0.7 }) if (value is null) { (_, value) = DigitReader.Read(img, r.X + dx, r.Y + dy, r.IconSize - dx, r.IconSize - dy, k * part, 4, white: pale); if (value is null && part < 0.8) (_, value) = DigitReader.Read(img, r.X + dx, r.Y + dy, r.IconSize - dx, r.IconSize - dy, k * part, 3, white: pale); }
        if (!found) return Def.Sticker && Def.Duration > 0 ? value : Def.Sticker ? value ?? 1 : r.Popping ? null : 1; // spillet skriver intet tal ved 1 stack
        return value is >= 1 && value <= Def.MaxStacks ? value : null;
    }

    /// <summary>Et ikon har skarpe kanter mod naboen og mod spillet over eller under. En væg i spillet har ikke.</summary>
    internal static bool HasFrame(PixelImage img, int x, int y, int size)
    {
        double left = 0, right = 0, up = 0, down = 0;
        for (int i = 2; i < size - 2; i++)
        {
            left += x < 2 ? 30 : Colors.Diff(img[x - 2, y + i], img[x + 1, y + i]);
            right += x + size + 1 >= img.Width ? 30 : Colors.Diff(img[x + size + 1, y + i], img[x + size - 2, y + i]);
            up += Colors.Diff(img[x + i, y - 2], img[x + i, y + 1]);
            down += Colors.Diff(img[x + i, y + size + 1], img[x + i, y + size - 2]);
        }
        double min = 10 * (size - 4);
        return (left > min || right > min) && (up > min || down > min);
    }
}

/// <summary>Finder alle kendte buffs i rækken øverst. Husker, hvor rækken og hvert ikon er.</summary>
public sealed class BuffBar
{
    /// <summary>Så mange pixels fra toppen af Roblox-vinduet undersøges.</summary>
    public const int BandHeight = 118;
    private const int RowMin = 42, RowMax = 70, SizeMin = 33, StickerSizeMin = 24, SizeMax = 50;

    private BuffTemplate[] _templates = [];
    private string _hive = "";
    /// <summary>Der ledes kun efter den slags hives buffs. Sættes af den tråd, der læser.</summary>
    public string Hive
    {
        get => _hive;
        set { if (value == _hive) return; _hive = value; _templates = Catalog.BuffsFor(value).Select(b => new BuffTemplate(b)).ToArray(); _lastCenter.Clear(); _lastFound.Clear(); }
    }
    public BuffBar(string hive = Catalog.Red) => Hive = hive;

    private readonly Dictionary<string, int> _lastCenter = [], _lastFound = [];
    private int? _row;
    private int _count, _countAge, _maxX = int.MaxValue;
    /// <summary>Hvor buff-rækken begynder i højden, når den er fundet.</summary>
    public int? Row => _row;
    private int _scan;

    /// <param name="ignore">Områder i billedet, der ikke må læses, fordi overlayets egne fliser ligger dér.</param>
    public Dictionary<string, BuffReading> Read(PixelImage img, IReadOnlyList<D.Rectangle> ignore)
    {
        _scan++;
        // Rækken er dér, hvor ikonernes kanter er. Den ligger fast, så hele området ses kun igennem en gang imellem, eller når kanterne er væk.
        var frame = _row is { } y0 ? RowFrame.At(img, y0) : default;
        if (_row is null || frame.Sure == 0 || _scan % 20 == 0)
        {
            var best = RowFrame.Best(img, RowMin, RowMax);
            if (_row is null ? best.Sure >= 1 : best.Y != _row && best.Sure >= 3 && best.Sure > frame.Sure + 1) { _row = best.Y; frame = best; }
        }
        // Så langt ude er der ikoner. Længere ude er det spillet, og det kan ligne hvad som helst.
        if (frame.Count >= _count || ++_countAge > 40) { _count = frame.Count; _countAge = 0; }
        _maxX = _count == 0 ? int.MaxValue : (_count + 2) * BuffTemplate.Size;
        if (_row is not { } y) return [];

        var result = Normal(img, y, ignore);
        for (int i = 0; i < _templates.Length; i++)
        {
            var t = _templates[i];
            if (result.ContainsKey(t.Def.Id)) { _lastFound[t.Def.Id] = _scan; continue; }
            // En buff, der lige var her, ledes der efter i hvert billede. De andre skiftes, så pc'en ikke arbejder for hårdt.
            bool recent = _scan - _lastFound.GetValueOrDefault(t.Def.Id, -99) < 12;
            if (!recent && (i + _scan) % 3 != 0) continue;
            if ((recent ? Shifted(img, y, t, ignore) : null) is { } moved) { result[t.Def.Id] = moved; _lastFound[t.Def.Id] = _scan; continue; }
            if (t.Def.Grey) continue; // et sort blad ligner for meget andet, når det ikke står præcis i rækken
            if (Popping(img, y, t, ignore) is { } r) { result[t.Def.Id] = r; _lastFound[t.Def.Id] = _scan; }
        }
        OnePerPlace(result);
        foreach (var t in _templates)
        {
            if (!result.TryGetValue(t.Def.Id, out var r)) continue;
            result[t.Def.Id] = r with { Stacks = t.ReadStacks(img, r) };
            _lastCenter[t.Def.Id] = r.X + r.IconSize / 2;
        }
        return result;
    }

    /// <summary>På hver plads i rækken er der kun ét ikon. Ligner to buffs hinanden (Pollen og Honey Mark), vinder den, der passer bedst.</summary>
    private static void OnePerPlace(Dictionary<string, BuffReading> found)
    {
        var kept = new List<BuffReading>();
        foreach (var (id, r) in found.OrderByDescending(f => f.Value.Score).ToList())
        {
            double center = r.X + r.IconSize / 2.0;
            if (kept.Any(k => Math.Abs(k.X + k.IconSize / 2.0 - center) < BuffTemplate.Size / 2.0)) found.Remove(id);
            else kept.Add(r);
        }
    }

    /// <summary>Rækken starter til venstre og har plads til ca. 30 ikoner. Andre programmers fliser længere ude tæller ikke.</summary>
    private int MaxX(PixelImage img) => _count > 30 ? Math.Min(_maxX, img.Width) : Math.Min(_maxX, (int)Math.Min(1220, img.Width * 0.8)); // står ikonerne kant mod kant længere ud, følger vi med

    /// <summary>Ikoner i normal størrelse.</summary>
    private Dictionary<string, BuffReading> Normal(PixelImage img, int y, IReadOnlyList<D.Rectangle> ignore)
    {
        var result = new Dictionary<string, BuffReading>();
        if (y + BuffTemplate.Size + 1 >= img.Height) return result;
        int maxX = Math.Min(MaxX(img), img.Width - BuffTemplate.Size);
        foreach (var t in _templates)
        {
            BuffReading? best = null;
            // Spillet tegner nogle gange et ikon en halv pixel forskudt. Dér, hvor buffen lige var, er kravet derfor lavere.
            int near = _scan - _lastFound.GetValueOrDefault(t.Def.Id, -99) < 40 && _lastCenter.TryGetValue(t.Def.Id, out int c) ? c - BuffTemplate.Size / 2 : -99;
            for (int eight = 0; eight <= maxX; eight += 8)
            for (uint maybe = t.Maybe(img, eight, y, BuffTemplate.Size); maybe != 0; maybe &= maybe - 1)
            {
                int x = eight + BitOperations.TrailingZeroCount(maybe); if (x > maxX) break;
                if (t.Match(img, x, y, BuffTemplate.Size, Math.Abs(x - near) <= 40 ? 0.76 : 0.88) is not { } r || Ignored(r, ignore)) continue;
                if (best is null || (best.NearlyEmpty && !r.NearlyEmpty) || (best.NearlyEmpty == r.NearlyEmpty && r.Score > best.Score)) best = r;
            }
            if (best is not null) result[t.Def.Id] = best;
        }
        return result;
    }

    /// <summary>Spillet tegner nogle gange et ikon en halv pixel for højt eller lavt. Så passer nabolinjen bedst. Der ses kun dér, hvor buffen lige var.</summary>
    private BuffReading? Shifted(PixelImage img, int row, BuffTemplate t, IReadOnlyList<D.Rectangle> ignore)
    {
        BuffReading? best = null;
        if (!_lastCenter.TryGetValue(t.Def.Id, out int c)) return null;
        int from = Math.Max(0, c - BuffTemplate.Size / 2 - 40), to = Math.Min(c - BuffTemplate.Size / 2 + 40, img.Width - BuffTemplate.Size);
        for (int y = row - 1; y <= row + 1; y += 2)
            for (int x = from; x <= to; x++)
                if (y >= 2 && y + BuffTemplate.Size + 1 < img.Height && t.Match(img, x, y, BuffTemplate.Size, 0.76) is { } r && !Ignored(r, ignore) && (best is null || r.Score > best.Score)) best = r;
        return best;
    }

    /// <summary>Når en buff fornyes, hopper ikonet i størrelse omkring sit midtpunkt. Under et boost sker det hele tiden.</summary>
    private BuffReading? Popping(PixelImage img, int row, BuffTemplate t, IReadOnlyList<D.Rectangle> ignore)
    {
        BuffReading? best = null;
        int? near = _lastCenter.TryGetValue(t.Def.Id, out int c) ? c : null;
        bool recent = _scan - _lastFound.GetValueOrDefault(t.Def.Id, -99) < 40;
        for (int size = t.Def.Sticker ? StickerSizeMin : SizeMin; size <= SizeMax; size++)
        {
            if (size == BuffTemplate.Size) continue;
            int y = row + (BuffTemplate.Size - size) / 2;
            if (y < 2 || y + size + 1 >= img.Height) continue;
            int maxX = Math.Min(MaxX(img), img.Width - size);
            for (int eight = 0; eight <= maxX; eight += 8)
            for (uint maybe = t.Maybe(img, eight, y, size); maybe != 0; maybe &= maybe - 1)
            {
                int x = eight + BitOperations.TrailingZeroCount(maybe); if (x > maxX) break;
                // Et nyt ikon efter det sidste i rækken hopper frem med fuld bund. Er den næsten tom, er det bare spillet, der ligner.
                // Naboen kan dække en kant, mens ikonet hopper. Dér, hvor buffen lige var, er kravet derfor lavere.
                double min = near is { } n && Math.Abs(x + size / 2 - n) <= 45 ? 0.78 : 0.86;
                if (t.Match(img, x, y, size, min) is { } r && !Ignored(r, ignore) && !r.NearlyEmpty && (recent || t.Def.Sticker || _count == 0 || x + size / 2 < _count * BuffTemplate.Size || r.High >= 0.8) && (best is null || r.Score > best.Score)) best = r;
            }
        }
        return best;
    }

    private static bool Ignored(BuffReading r, IReadOnlyList<D.Rectangle> ignore)
    {
        var box = new D.Rectangle(r.X, r.Y, r.IconSize, r.IconSize);
        foreach (var i in ignore) if (i.IntersectsWith(box)) return true;
        return false;
    }
}
/// <summary>Læser de runde tællere lige over hotbaren (X-Flame og Scorching Star).</summary>
public sealed class CounterRow
{
    private const int Size = 35;
    private (CounterDef Def, IconPoint[] Symbol, IconPoint[] Base)[] _templates = [];
    private string _hive = "";
    public string Hive { get => _hive; set { if (value != _hive) { _hive = value; _places.Clear(); _tries.Clear(); Load(); } } }

    public CounterRow(string hive = Catalog.Red) => Hive = hive;

    private void Load()
    {
        _templates = Catalog.CountersFor(_hive).Concat(Catalog.ZoomedFor(_hive)).DistinctBy(c => c.Id).Select(c =>
        {
            var icon = Catalog.IconPixels(c.Id + "_find");
            var points = new List<IconPoint>();
            for (int y = 2; y < Size - 2; y++)
                for (int x = 2; x < Size - 2; x++)
                {
                    if ((x - 17) * (x - 17) + (y - 17) * (y - 17) > 230 || (y >= 18 && x >= 11)) continue; // udenfor cirklen, eller tal
                    var p = icon[x, y];
                    points.Add(new IconPoint(x, y, p.R, p.G, p.B));
                }
            // Alle tællere har samme olivengrønne bund. Det er symbolets røde og orange pixels, der skiller dem ad.
            // Star Saw og Coconut Combo kendes på det hvide og blå, som bunden slet ikke har.
            bool pale = Catalog.Zoomed.Any(z => z.Id == c.Id) || c.Hive is Catalog.Blue or Catalog.White;
            var symbol = points.Where(p => (p.R > 170 && p.G < 150) || (pale && p.B > 95) || (c.Own && (p.X - 17) * (p.X - 17) + (p.Y - 17) * (p.Y - 17) <= 121 && (p.B >= 62 || Math.Abs(p.R - p.G) >= 34))).ToArray();
            return (c, symbol, points.Except(symbol).ToArray());
        }).ToArray();
    }

    /// <summary>Området i Roblox-vinduet, hvor tællerne ligger.</summary>
    public static D.Rectangle Band(int clientWidth, int clientHeight)
    {
        int left = Math.Max(0, clientWidth / 2 - 270), top = Math.Max(0, clientHeight - 155);
        return new D.Rectangle(left, top, Math.Min(540, clientWidth - left), Math.Min(75, clientHeight - top));
    }

    private readonly Dictionary<string, (int X, int Y)> _places = [];
    private readonly Dictionary<string, int> _tries = [];
    private int _round;

    /// <summary>Hvor tælleren er, eller sidst var. Under nedkøling er den for bleg til at blive genkendt, men den flytter sig ikke.</summary>
    public D.Rectangle? Area(string id) => _places.TryGetValue(id, out var p) ? new D.Rectangle(p.X - 3, p.Y - 3, LensWidth, LensHeight) : null;
    public const int LensWidth = 43, LensHeight = 42;

    public Dictionary<string, int?> Read(PixelImage img)
    {
        var result = new Dictionary<string, int?>(); var scores = new Dictionary<string, double>();
        bool turn = _round++ % 8 == 0; // hele området gennemsøges kun en gang imellem
        foreach (var (def, symbol, ground) in _templates)
        {
            // Ikke alle i blå hive har alle tre tællere. En, der aldrig er set, ledes der sjældnere efter.
            int tries = _tries.GetValueOrDefault(def.Id); bool search = turn && (tries < 8 || _hive != Catalog.Blue || _round / 8 % 5 == 0);
            double best = 0; int bx = 0, by = 0;
            void Try(int x, int y)
            {
                if (x < 0 || y < 0 || x + Size > img.Width || y + Size > img.Height) return;
                double s = Share(img, x, y, symbol, def.Need, def.Off);
                double o = s == 0 ? 0 : Share(img, x, y, ground, def.Need, def.Off);
                if (o > 0 && s + o > best) { best = s + o; bx = x; by = y; }
            }
            if (_places.TryGetValue(def.Id, out var last))
                for (int y = last.Y - 1; y <= last.Y + 1; y++)
                    for (int x = last.X - 1; x <= last.X + 1; x++) Try(x, y);
            if (best == 0 && search)
                for (int y = 0; y + Size <= img.Height; y++)
                    for (int x = 0; x + Size <= img.Width; x++) Try(x, y);
            if (best == 0) { if (search && !_places.ContainsKey(def.Id)) _tries[def.Id] = tries + 1; continue; }
            // To tællere kan ikke stå samme sted. Så er det den, der ligner mest.
            if (scores.Keys.FirstOrDefault(o => Math.Abs(_places[o].X - bx) < 12 && Math.Abs(_places[o].Y - by) < 12) is { } other)
            {
                if (scores[other] >= best) { _places.Remove(def.Id); continue; }
                result.Remove(other); scores.Remove(other); _places.Remove(other);
            }
            scores[def.Id] = best;
            _tries.Remove(def.Id);
            _places[def.Id] = (bx, by);
            if (def.Id == "starsaw" && _hive != Catalog.White) continue; // her er kun billedet interessant
            int? value = CircleDigits.Read(img, bx, by); if (value is null && def.Ready && !HasInk(img, bx, by)) value = def.Max;
            result[def.Id] = value <= def.Max ? value : null;
        }
        return result;
    }
    /// <summary>Står der noget tal på cirklen? Hvide punkter med sort lige ved siden af, dér hvor tallene plejer at stå.</summary>
    private static bool HasInk(PixelImage img, int x, int y)
    {
        int ink = 0;
        for (int j = 19; j < 34; j++)
            for (int i = 11; i < 36; i++)
            {
                if (!img.Contains(x + i, y + j) || !img.Contains(x + i + 3, y + j) || img[x + i, y + j] is var p && Math.Min(p.R, Math.Min(p.G, p.B)) < 200) continue;
                for (int d = -3; d <= 3; d++) if (img[x + i + d, y + j] is var q && Math.Max(q.R, Math.Max(q.G, q.B)) < 60) { ink++; break; }
            }
        return ink > 12;
    }

    private static double Share(PixelImage img, int x, int y, IconPoint[] points, double min, int off)
    {
        int miss = 0, maxMiss = (int)(points.Length * (1 - min));
        foreach (var p in points)
            if (p.Diff(img[x + p.X, y + p.Y]) > off && ++miss > maxMiss) return 0;
        return 1 - miss / (double)points.Length;
    }
}
