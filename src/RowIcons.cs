using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using D = System.Drawing;

namespace BssOverlay;

/// <summary>
/// Et ikon i buff-rækken, som brugeren selv har peget på. Det genkendes på tegningen, række for række:
/// når buffen løber ud, bliver bunden mørkere, men tegningen er den samme. Det nederste højre hjørne ses der bort fra, for dér står tallet.
/// </summary>
public sealed class RowIcon
{
    public const int Size = BuffTemplate.Size;
    private const int DigitTop = 21, DigitLeft = 8;
    /// <param name="Values">Hvordan rækken kan se ud: som da den blev udpeget, med fuld bund og med tømt (mørk eller grå) bund.</param>
    private readonly record struct Line(int Y, int[] X, float[][] Values, float Length);

    private readonly Line[] _lines, _quick;
    private readonly float _total;
    private readonly IconPoint[] _drawing;
    private readonly bool _dark;
    public int[] Pixels { get; }
    public string Name { get; }
    private readonly int _full;       // den fulde bunds farve
    private readonly int[][] _bottom; // hvor bunden kan ses, række for række

    private readonly int[][] _wide;   // de rækker, hvor tegningen dækker venstre side: bunden i hele rækken. Tallet kan ligge oven på noget af den.
    private readonly int? _ground;
    /// <summary>En drik har aldrig et tal i hjørnet, så dér må hele tegningen bruges.</summary>
    private readonly bool _plain;

    /// <param name="ground">Bundens farve, når den kendes. Så skal bunden også passe: Field Winds har samme tegning som et boost, men hvid bund.</param>
    public RowIcon(int[] pixels, int? ground = null, string name = "")
    {
        Pixels = pixels; _ground = ground; _plain = ground == RowIcons.DrinkGround; Name = name;
        var img = PixelImage.Of(Size, Size, pixels);
        var straight = Enumerable.Range(0, Size).ToArray();
        // Bunden tømmes oppefra, så de nederste rækker har den fulde farve længst. Den tømte del er gennemsigtig:
        // lidt af farven og mest af spillet bagved, som kan være mørkt, mellem eller lyst.
        var grounds = new List<int>();
        foreach (int full in new[] { Middle(Size - 4), Middle(Size - 1) })
            foreach (int c in new[] { full, Mix(full, 35), Mix(full, 110), Mix(full, 190) })
                if (grounds.All(g => RoundCut.Diff(g, c) > 40)) grounds.Add(c);
        _lines = Enumerable.Range(2, Size - 4).Select(y => Make(y, Enumerable.Range(2, (_plain || y < DigitTop ? Size - 2 : DigitLeft) - 2).ToArray())).Where(l => l.Length > 90).ToArray();
        _total = _lines.Sum(l => l.Length);
        _quick = _lines.OrderByDescending(l => l.Length).Take(5).Select(l => Make(l.Y, l.X.Where((_, i) => i % 2 == 0).ToArray())).ToArray();

        // Selve tegningen har samme farve hele tiden, uanset hvad der er bagved. Kanter er udviskede og tæller ikke med.
        _drawing = (from y in Enumerable.Range(2, Size - 4) let under = Middle(y)
                    from x in Enumerable.Range(2, (_plain || y < DigitTop ? Size - 2 : DigitLeft) - 2)
                    let p = img[x, y] where Colors.Diff(p, ((under >> 16) & 255, (under >> 8) & 255, under & 255)) >= (_ground is null ? 60 : 38) // kendes bunden, må tegningen gerne ligne den lidt (græskarret er orange på gulbrunt)
                        && Colors.Diff(p, img[x - 1, y]) < 45 && Colors.Diff(p, img[x + 1, y]) < 45 && Colors.Diff(p, img[x, y - 1]) < 45 && Colors.Diff(p, img[x, y + 1]) < 45
                    select new IconPoint(x, y, p.R, p.G, p.B)).ToArray();
        _full = _ground ?? Middle(Size - 4);
        _bottom = Enumerable.Range(0, Size).Select(y => Enumerable.Range(1, Size - 2)
            .Where(x => (_plain || y < DigitTop || x < DigitLeft) && (_ground is { } g ? RoundCut.Diff(pixels[y * Size + x] & 0xFFFFFF, g) <= 24 && (!_plain || Clean(x, y, g)) : x <= 3 || x >= Size - 4)).ToArray()).ToArray();
        _wide = Enumerable.Range(0, Size).Select(y => _ground is not { } g || _bottom[y].Length >= 3 ? [] : Enumerable.Range(1, Size - 2).Where(x => RoundCut.Diff(pixels[y * Size + x] & 0xFFFFFF, g) <= 24).ToArray()).ToArray();
        _dark = _drawing.Length > 0 && _drawing.Average(p => Colors.Max((p.R, p.G, p.B))) < 90;

        // Drikkene har en blød kant om tegningen. Kun bund, der har bund på alle fire sider, tæller.
        bool Clean(int x, int y, int g) => new[] { (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) }.All(n => n.Item2 is < 0 or >= Size || RoundCut.Diff(pixels[n.Item2 * Size + n.Item1] & 0xFFFFFF, g) <= 24);
        Line Make(int y, int[] xs)
        {
            var seen = new float[xs.Length * 3]; float length = Read(img, 0, 0, straight, y, xs, seen);
            var all = new List<float[]> { seen }; int bottom = Middle(y);
            foreach (int color in grounds)
            {
                var other = (int[])pixels.Clone(); int drawn = 0;
                foreach (int x in xs) if (RoundCut.Diff(other[y * Size + x] & 0xFFFFFF, bottom) < 60) other[y * Size + x] = color; else drawn++;
                var v = new float[xs.Length * 3];
                if (drawn >= 3 && Read(PixelImage.Of(Size, Size, other), 0, 0, straight, y, xs, v) > 90) all.Add(v);
            }
            foreach (var v in all) { float n = MathF.Sqrt(v.Sum(f => f * f)); if (n > 0) for (int i = 0; i < v.Length; i++) v[i] /= n; }
            return new Line(y, xs, [.. all], length);
        }
        static int Mix(int color, int behind)
        {
            int Of(int shift) => (int)(0.3 * ((color >> shift) & 255) + 0.7 * behind);
            return Of(16) << 16 | Of(8) << 8 | Of(0);
        }
        // Bundens farve i en række: den midterste af pixels ved de to kanter.
        int Middle(int y)
        {
            if (_ground is { } fixedColor) return fixedColor;
            int[] at = y < DigitTop ? [2, 3, 4, 33, 34, 35] : [2, 3, 4, 5];
            int Of(int shift) => at.Select(x => (pixels[y * Size + x] >> shift) & 255).Order().ElementAt(at.Length / 2);
            return Of(16) << 16 | Of(8) << 8 | Of(0);
        }
    }

    public bool IsDrink => _plain;

    /// <summary>Er der nok tegning til at kende ikonet igen? En ensfarvet flade ligner alt muligt.</summary>
    public bool Usable => _lines.Length >= 10 && _total > 2500;

    /// <summary>Rækkens farver uden deres gennemsnit. Giver længden, altså hvor meget der er at se på.</summary>
    private static float Read(PixelImage img, int x, int y, int[] map, int row, int[] xs, Span<float> v)
    {
        var data = img.Data; int at = (y + map[row]) * img.Width + x, n = xs.Length; float r = 0, g = 0, b = 0;
        for (int i = 0; i < n; i++)
        {
            int p = data[at + map[xs[i]]];
            r += v[3 * i] = (p >> 16) & 255; g += v[3 * i + 1] = (p >> 8) & 255; b += v[3 * i + 2] = p & 255;
        }
        r /= n; g /= n; b /= n; float sum = 0;
        for (int i = 0; i < n; i++)
        {
            float a = v[3 * i] -= r, c = v[3 * i + 1] -= g, d = v[3 * i + 2] -= b;
            sum += a * a + c * c + d * d;
        }
        return MathF.Sqrt(sum);
    }

    private static readonly int[][] Maps = Enumerable.Range(0, 64).Select(size => Enumerable.Range(0, Size).Select(i => (int)((i + 0.5) * size / Size)).ToArray()).ToArray();

    /// <summary>Hvor godt ligner det ikonet her? 1 er helt ens, 0 er slet ikke.</summary>
    public double Score(PixelImage img, int x, int y, int size, double enough)
    {
        double quick = Total(_quick, img, x, y, size), drawn = quick < 0.4 ? 0 : Drawn(img, x, y, size);
        if (quick < enough - 0.2 && drawn == 0) return 0;
        double all = Total(_lines, img, x, y, size);
        // Passer tegningen, og er der en kant om ikonet, må resten gerne være sløret af det, der er bagved.
        // En sort tegning ligner mørke steder i spillet, så dér skal resten passe næsten helt. Et ikon, der passer over det hele, vinder altid.
        return all < enough && all >= (_dark ? 0.8 : 0.6) && drawn > 0 && y >= 2 && y + size + 1 < img.Height && BuffTemplate.HasFrame(img, x, y, size) ? enough + 0.001 * drawn : all;
    }

    /// <summary>Hvor meget er der tilbage, fra 0 til 1? Bunden tømmes oppefra. Dækker tegningen kanten, er svaret et interval.</summary>
    /// <returns>Clear er falsk, når spillet bagved har næsten samme farve som bunden. Så ligner en tømt bund en fuld, og svaret kan ikke bruges.
    /// Solid er sand, når hele bunden har præcis den samme farve. Det har den kun, når buffen lige er begyndt.</returns>
    public (double Low, double High, bool Clear, bool Solid) Fill(PixelImage img, int x, int y, int size)
    {
        if (_ground is not null) return KnownFill(img, x, y, size);
        var map = Maps[size]; int[] red = new int[9], green = new int[9], blue = new int[9]; int n = 0;
        for (int row = 34; row <= 36; row++) for (int col = 1; col <= 3; col++) { var p = img[x + map[col], y + map[row]]; (red[n], green[n], blue[n]) = p; n++; }
        Array.Sort(red); Array.Sort(green); Array.Sort(blue);
        // Farven, som den er på denne skærm. Er den helt forkert, er også det nederste tømt.
        (int R, int G, int B) want = ((_full >> 16) & 255, (_full >> 8) & 255, _full & 255), here = (red[4], green[4], blue[4]);
        if (Colors.Diff(here, want) > 40) here = want;
        int limit = size == Size ? 16 : 26, full = Size, dim = -1, misses = 0;
        for (int row = Size - 2; row >= 1; row--)
        {
            if (_bottom[row].Length < 3) continue;
            int ok = 0; foreach (int col in _bottom[row]) if (Colors.Diff(img[x + map[col], y + map[row]], here) <= limit) ok++;
            if (ok >= _bottom[row].Length * 0.6) { full = row; dim = -1; misses = 0; }
            else { if (++misses == 1) dim = row; if (misses == 2) break; }
        }
        double low = Size - full, high = dim < 0 ? Size : Size - dim - 1;
        if (dim < 0 && full <= 3) low = Size;
        // Lige over og under ikonet ses spillet frit. Ville den farve ligne bunden, når den skinner igennem?
        int alike = 0, same = 0, seen = 0;
        foreach (int line in new[] { y - 3, y + size + 2 })
            for (int col = 1; col < size; col += 3)
            {
                if (!img.Contains(x + col, line)) continue;
                var b = img[x + col, line]; seen++;
                int far = Colors.Diff(((int)(0.3 * here.R + 0.7 * b.R), (int)(0.3 * here.G + 0.7 * b.G), (int)(0.3 * here.B + 0.7 * b.B)), here);
                if (far <= limit + 8) alike++; if (far <= 12) same++;
            }
        int even = 0, all = 0;
        if (low == Size && same * 3 < seen)
            for (int row = 1; row <= Size - 2; row++) foreach (int col in _bottom[row]) { all++; if (Colors.Diff(img[x + map[col], y + map[row]], here) <= 12) even++; }
        return (low / Size, Math.Max(low, high) / Size, alike * 6 < seen, all > 0 && even >= all * 0.93);
    }

    // Målt i spillet. Et boosts fulde bund er 83 % guld og 17 % af det, der er bagved. En tømt bund er halvt gennemsigtig og meget mørkere,
    // så de to kan ikke forveksles, uanset hvad der er bagved. Det samme gælder rød: en tømt bund bliver aldrig så rød som en fuld.
    // Drikkenes gul-orange er målt i to videoer: rød 220-253, grøn 191-205 og blå 73-122.
    private bool Full((int R, int G, int B) p) => _plain ? p.R >= 206 && p.G is >= 168 and <= 226 && p.B is >= 44 and <= 138 : _ground == RowIcons.StingerGround ? p.R >= 202 && p.G <= 62 && p.B <= 62 : p.R is >= 179 and <= 232 && p.G is >= 158 and <= 213 && p.B is >= 44 and <= 112;
    private bool Emptied((int R, int G, int B) p) => _plain ? p.R is >= 36 and < 206 && p.G is >= 26 and <= 200 && p.B is >= 8 and <= 190 : _ground == RowIcons.StingerGround ? p.R is >= 48 and <= 197 && p.G <= 134 && p.B <= 134 : p.R is >= 70 and < 179 && p.G is >= 62 and <= 174 && p.B is >= 16 and <= 134;

    /// <summary>Bunden er fuld fra en bestemt linje og ned. Spillets egen sorte infoboks kan dække det nederste, så det er den øverste fulde linje, der tæller.</summary>
    private (double Low, double High, bool Clear, bool Solid) KnownFill(PixelImage img, int x, int y, int size)
    {
        var map = Maps[size]; var kind = new int[Size]; // 1 = fuld, -1 = tømt, 2 = noget andet dækker, 0 = tegningen fylder det hele
        for (int row = 0; row < Size; row++)
        {
            int full = 0, gone = 0;
            if (_plain && _bottom[row].Length < 3)
            {
                // Kruset når næsten helt ud til kanten. Den yderste kolonne er altid bund, og den er nok.
                if (RoundCut.Diff(Pixels[row * Size] & 0xFFFFFF, RowIcons.DrinkGround) > 24) continue;
                var p = img[x + map[0], y + map[row]]; kind[row] = Full(p) ? 1 : Emptied(p) ? -1 : 0;
                continue;
            }
            if (_bottom[row].Length < 3)
            {
                // Hvide og sorte pixels er tallet. Resten skal være enige.
                foreach (int col in _wide[row]) { var p = img[x + map[col], y + map[row]]; if (Full(p)) full++; else if (Emptied(p)) gone++; }
                if (full + gone >= Math.Max(3, _wide[row].Length * 0.4)) kind[row] = full >= (full + gone) * 0.8 ? 1 : gone >= (full + gone) * 0.8 ? -1 : 0;
                continue;
            }
            foreach (int col in _bottom[row]) { var p = img[x + map[col], y + map[row]]; if (Full(p)) full++; else if (Emptied(p)) gone++; }
            kind[row] = full >= _bottom[row].Length * 0.6 ? 1 : gone >= _bottom[row].Length * 0.6 ? -1 : 2;
        }
        // Det stykke, der har flest fulde linjer og færrest andre.
        int best = 0, top = -1, sum = 0, from = 0;
        for (int row = 0; row < Size; row++)
        {
            if (sum <= 0) { sum = 0; from = row; }
            sum += kind[row] == 1 ? 1 : kind[row] == 0 ? 0 : -2;
            if (sum > best) { best = sum; top = from; }
        }
        while (top >= 0 && kind[top] != 1) top++;
        int above = -1, seen = 0; for (int row = 0; row < (top < 0 ? Size : top); row++) if (kind[row] == -1) { above = row; seen++; } else if (kind[row] == 2 && top >= 0) above = row; // meget lyst bagved
        if (top < 0 && seen < 3) return (0, 1, false, false);
        double low = top < 0 ? 0 : Size - top, high = Size - above - 1;
        if (top is >= 0 and <= 1 && above < 0) low = high = Size;
        return (low / Size, Math.Max(low, high) / Size, true, low == Size);
    }

    /// <summary>Tallet nederst til højre. Spillet skriver intet ved ét.</summary>
    public int? ReadStacks(PixelImage img, int x, int y, int size)
    {
        if (_plain) return 1;
        double k = size / (double)Size; int dx = (int)(DigitLeft * k), dy = (int)(DigitTop * k);
        var (found, value) = DigitReader.Read(img, x + dx, y + dy, size - dx, size - dy, k);
        return found ? value : size == Size ? 1 : null;
    }

    /// <summary>Bunden tømmes oppefra, så den nederste venstre kant har den rigtige farve længst. Tallet står til højre.</summary>
    public bool GroundFits(PixelImage img, int x, int y, int size)
    {
        if (_ground is null) return true;
        var map = Maps[size]; int fits = 0, seen = 0;
        for (int row = 34; row <= 36; row++)
            for (int col = 1; col <= 4; col++) { seen++; if (Full(img[x + map[col], y + map[row]])) fits++; }
        return fits * 4 >= seen;
    }

    private double Drawn(PixelImage img, int x, int y, int size)
    {
        if (_drawing.Length < 50) return 0;
        var map = Maps[size]; int miss = 0, most = _drawing.Length / 10;
        foreach (var p in _drawing) if (p.Diff(img[x + map[p.X], y + map[p.Y]]) > 48 && ++miss > most) return 0;
        return 1 - miss / (double)_drawing.Length;
    }

    /// <summary>Summen af a·b, otte tal ad gangen.</summary>
    private static float Dot(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        int n = System.Numerics.Vector<float>.Count, i = 0; var sum = System.Numerics.Vector<float>.Zero;
        for (; i <= a.Length - n; i += n) sum += new System.Numerics.Vector<float>(a[i..]) * new System.Numerics.Vector<float>(b[i..]);
        float all = System.Numerics.Vector.Sum(sum);
        for (; i < a.Length; i++) all += a[i] * b[i];
        return all;
    }

    private static double Total(Line[] lines, PixelImage img, int x, int y, int size)
    {
        Span<float> v = stackalloc float[Size * 3]; double sum = 0, all = 0; var map = Maps[size];
        foreach (var l in lines)
        {
            float length = Read(img, x, y, map, l.Y, l.X, v), best = 0;
            all += l.Length;
            if (length < Math.Min(60, l.Length * 0.25f)) continue;
            foreach (var way in l.Values)
            {
                float dot = Dot(way, v);
                best = Math.Max(best, dot);
            }
            sum += l.Length * (best / length);
        }
        return all == 0 ? 0 : sum / all;
    }
}

/// <summary>Finder et udpeget ikon, hvor end det er i rækken, og følger med, når andre buffs skubber til det.</summary>
/// <param name="every">Så tit ses hele rækken igennem efter et ikon, der ikke er fundet endnu.</param>
public sealed class RowFinder(int every = 3, int turn = 0)
{
    public const double Sure = 0.86, Known = 0.76;
    /// <summary>Drikkenes tegning er så særlig, at intet andet i spillet kommer over 0,5. Så må de gerne være sløret mere af det bagved.</summary>
    private const double SureDrink = 0.72, KnownDrink = 0.64;
    private int? _center;
    private RowIcon? _last;
    private int _missed, _turn = turn;

    /// <summary>Det, der blev fundet, var et andet ikon.</summary>
    public void Forget() { _center = null; _last = null; _missed = 0; }

    /// <summary>Midten af ikonet, eller null, når det ikke er i rækken.</summary>
    public (int Center, double Score, RowIcon Icon, int Size)? Find(PixelImage img, int row, RowIcon[] icons)
    {
        if (icons.Length == 0) return null;
        double best = 0; int center = 0, big = 0; RowIcon? who = null;
        void Try(RowIcon icon, int x, int size)
        {
            int y = row + (RowIcon.Size - size) / 2;
            if (x < 0 || y < 0 || x + size > img.Width || y + size > img.Height) return;
            double need = _center is { } c && Math.Abs(x + size / 2 - c) <= 45 ? icon.IsDrink ? KnownDrink : Known : icon.IsDrink ? SureDrink : Sure;
            if (need is Sure or SureDrink && !icon.GroundFits(img, x, y, size)) return; // hurtig at tjekke, så den tages først
            double s = icon.Score(img, x, y, size, need);
            if (s >= need && s > best) { best = s; center = x + size / 2; who = icon; big = size; }
        }
        int end = (int)Math.Min(1220, img.Width * 0.8); if (RowFrame.At(img, row).Count is > 30 and var many) end = Math.Min(img.Width - RowIcon.Size, Math.Max(end, many * RowIcon.Size));
        // Først dér, hvor det lige var. Så skifter luppen heller ikke frem og tilbage, når man har to boosts.
        if (_last is { } same && _center is { } at && icons.Contains(same)) for (int x = at - 19 - 45; x <= at - 19 + 45; x++) Try(same, x, RowIcon.Size);
        // Så alle pladserne i rækken for alle ikoner: her dukker et nyt ikon op, og det skal ses med det samme.
        if (best == 0) foreach (var icon in icons) for (int x = 0; x <= end; x += RowIcon.Size) for (int d = -1; d <= 1; d++) Try(icon, x + d, RowIcon.Size);
        // Til sidst alle andre steder, hvis rækken er midt i at rykke sig. Det er dyrt, så ét ikon ad gangen.
        if (best == 0 && ++_turn % (_center is null ? every : 3) == 0) { var icon = icons[_turn / 3 % icons.Length]; for (int x = 0; x <= end; x++) Try(icon, x, RowIcon.Size); }
        // Ikonet hopper i størrelse, når buffen fornyes. Det sker dér, hvor det lige var.
        if (best == 0 && _center is { } near)
            foreach (var icon in _last is { } l && icons.Contains(l) ? [l] : icons)
                for (int size = 33; size <= 50; size++)
                    if (size != RowIcon.Size) for (int x = near - size / 2 - 40; x <= near - size / 2 + 40; x++) Try(icon, x, size);
        if (best == 0) { if (++_missed > 20) { _center = null; _last = null; } return null; }
        _missed = 0; _center = center; _last = who;
        return (center, best, who!, big);
    }
}

/// <summary>De ikoner, der følges i rækken: dem, BSS Boost Overlay kender fra start, og dem, brugeren selv har peget på (de gemmes som små billeder på pc'en).</summary>
public static class RowIcons
{
    public const string Stinger = "stinger", Boost = "fieldboost", Smoothie = "smoothie", Purple = "purple";
    private const int Most = 8;
    /// <summary>Test bruger sin egen mappe.</summary>
    internal static string? TestFolder;
    private static string? Folder => TestFolder ?? (Settings.TestMode ? null : Path.Combine(Path.GetDirectoryName(Settings.FilePath)!, "icons"));

    internal const int BoostGround = 0xB8A452, StingerGround = 0xFF0000, DrinkGround = 0xF5C757;
    private static readonly RowIcon[] KnownStinger = BuiltIn("row_stinger", StingerGround), KnownBoosts = BuiltIn("row_boost_", BoostGround), KnownSmoothie = BuiltIn("row_drink_smoothie", DrinkGround), KnownPurple = BuiltIn("row_drink_purple", DrinkGround);

    private static RowIcon[] BuiltIn(string start, int ground) =>
        typeof(RowIcons).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(start, StringComparison.Ordinal)).Order().Select(n => new RowIcon(Catalog.IconPixels(n).Data, ground, NameOf(n))).ToArray();

    internal static RowIcon[] BuiltInBoosts => KnownBoosts;

    /// <summary>Kan ikonet være det, brugeren leder efter? Alle field boosts har guldbund, og en Stinger er rød. Navnet er sat, når BSS Boost Overlay allerede kender det.</summary>
    public static (bool Can, string? Name) Check(string kind, RowIcon icon)
    {
        var img = PixelImage.Of(RowIcon.Size, RowIcon.Size, icon.Pixels); var known = kind == Stinger ? KnownStinger : KnownBoosts;
        if (known.Length == 0 || !known[0].GroundFits(img, 0, 0, RowIcon.Size)) return (false, null);
        // Uret er mere orange end et boost.
        if (kind == Boost && Enumerable.Range(0, 12).Count(i => img[1 + i % 4, 33 + i / 4] is var p && p.R - p.G > 45) > 6) return (false, null);
        return (true, known.Select(k => (k.Name, Score: k.Score(img, 0, 0, RowIcon.Size, RowFinder.Known))).Where(k => k.Score >= RowFinder.Known).OrderByDescending(k => k.Score).FirstOrDefault().Name);
    }

    private static string NameOf(string file) => file.Split('_')[^1] switch
    {
        "blueflower" => "Blue Flower", "mountain" => "Mountain Top", "pepper" => "Pepper", "pine" => "Pine Tree", "hub" => "Hub", "smoothie" => "Super Smoothie", "purple" => "Purple Potion", var x => char.ToUpperInvariant(x[0]) + x[1..]
    };

    /// <summary>Alt, der skal kigges efter.</summary>
    public static RowIcon[] All(string kind) => kind == Smoothie ? KnownSmoothie : kind == Purple ? KnownPurple : [.. kind == Stinger ? KnownStinger : KnownBoosts, .. Load(kind)];

    /// <summary>Kun dem, brugeren selv har peget på.</summary>
    public static RowIcon[] Load(string kind)
    {
        var list = new List<RowIcon>();
        if (Folder is not { } folder || !Directory.Exists(folder)) return [];
        foreach (string file in Directory.GetFiles(folder, kind + "_*.png").Order().Take(Most))
            try
            {
                using var bmp = new D.Bitmap(file);
                if (bmp.Width == RowIcon.Size && bmp.Height == RowIcon.Size) list.Add(new RowIcon(PixelImage.From(bmp).Data, null, kind == Stinger ? "Stinger" : "Field Boost"));
            }
            catch (Exception e) when (e is ArgumentException or IOException or System.Runtime.InteropServices.ExternalException) { } // et ødelagt billede springes over
        return [.. list];
    }

    /// <summary>Der er kun én slags Stinger, så et nyt valg afløser det gamle. Der kan være flere slags field boost, så de lægges til.</summary>
    public static bool Add(string kind, RowIcon icon)
    {
        if (!icon.Usable || Folder is not { } folder) return false;
        try
        {
            if (kind == Stinger) Clear(kind);
            Directory.CreateDirectory(folder);
            int n = 1; while (n < Most && File.Exists(Name(n))) n++;
            using var bmp = new D.Bitmap(RowIcon.Size, RowIcon.Size);
            for (int i = 0; i < icon.Pixels.Length; i++) bmp.SetPixel(i % RowIcon.Size, i / RowIcon.Size, D.Color.FromArgb(icon.Pixels[i] | 255 << 24));
            bmp.Save(Name(n));
            return true;
            string Name(int i) => Path.Combine(folder, $"{kind}_{i}.png");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException) { return false; }
    }

    public static void Clear(string kind)
    {
        if (Folder is not { } folder || !Directory.Exists(folder)) return;
        foreach (string file in Directory.GetFiles(folder, kind + "_*.png"))
            try { File.Delete(file); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
