using System;

namespace BssOverlay;

/// <summary>
/// Hver tredje Stinger sætter en Star Saw i gang, og den varer 30 sekunder. Spillet viser ingen tid, men tallet på cirklen
/// tæller Stingers (0, 1, 2) og begynder forfra i det øjeblik, saven kommer. Det er dét, der startes på.
/// </summary>
public sealed class SawTimer
{
    public const double Duration = 30;
    private int? _number, _next;
    private int _same;
    private double _nextAt, _seen = double.NegativeInfinity, _end = double.NegativeInfinity;

    public double End => _end;

    // Tallene 0, 1 og 2, som de står på cirklen: # er altid hvidt, o er altid sort. Resten er spillet bagved, og det tæller ikke med.
    private const int Left = 26, Top = 21;
    private static readonly string[][] Shapes =
    [
        ["..............", ".oooooooooo...", "..oo....ooo...", ".oo######oo...", ".o.#.oo.#.o...", ".o##oooo##o...", "oo#.o..o##o...", "oo#.o..o##o...", "oo#.o..o##o...", "oo#.o.oo##o...", ".o##oooo##o...", ".o##.oo.#.o...", ".oo######o....", ".ooo###.oo....", ".oooooooo....."],
        ["..............", "..............", ".......o..o...", "........##o...", "........##o...", ".......o.#o...", ".......o.#o...", ".......o.#o...", ".......o.#o...", ".......o.#o...", ".......o.#o...", ".......o.#o...", ".......o.#o...", ".........#o...", "........o.o..."],
        ["..............", "...ooooo......", "..oo.##.ooo...", ".oo######oo...", "...#.oo.#.o...", ".oo.oooo##o...", ".ooooooo#.o...", "..oooo.##o....", ".oooo###oo....", "..oo##.oo.....", "..o##ooo......", "..o#.oooooo...", ".o.#######o...", ".o########o...", "ooooooooooo..."]
    ];

    /// <summary>Tallet på Star Saw-cirklen. Det kan også læses på hvid baggrund, for den sorte kant er med.</summary>
    public static int? Number(ZoomPicture p)
    {
        for (int n = 0; n < Shapes.Length; n++)
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (Fits(p, Shapes[n], Left + dx, Top + dy)) return n;
        return RoundCut.Number(p);
    }

    private static bool Fits(ZoomPicture p, string[] shape, int left, int top)
    {
        int white = 0, whiteOk = 0, black = 0, blackOk = 0;
        for (int y = 0; y < shape.Length; y++)
            for (int x = 0; x < shape[y].Length; x++)
            {
                char c = shape[y][x]; int px = left + x, py = top + y;
                if (c == '.' || px < 0 || py < 0 || px >= p.Width || py >= p.Height) continue;
                int v = p.Pixels[py * p.Width + px], r = (v >> 16) & 255, g = (v >> 8) & 255, b = v & 255;
                if (c == '#') { white++; if (Math.Min(r, Math.Min(g, b)) > 150) whiteOk++; } else { black++; if (Math.Max(r, Math.Max(g, b)) < 130) blackOk++; }
            }
        return white > 0 && whiteOk >= white * 0.92 && blackOk >= black * 0.92;
    }

    /// <param name="number">Tallet på Star Saw-cirklen, eller null, når det ikke kan læses.</param>
    public void Update(int? number, double now)
    {
        if (number is not { } n || n > 9) return;
        if (n != _next) { _next = n; _nextAt = now; _same = 1; return; }
        if (++_same < 4) return; // et enkelt forkert læst tal må ikke starte uret
        // Har cirklen været væk længe, kan man have skiftet server, og så begynder tallet også forfra.
        if (_number is { } was && was != n && now - _seen < 15 && ((was == 2 && n < 2) || (was < 3 && n == 3))) _end = _nextAt + Duration;
        _number = n; _seen = now;
    }
}
