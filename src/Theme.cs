using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace BssOverlay;

/// <summary>
/// Farverne i menuen og på fliserne, bygget som spillets quest-tavler: en kraftig tavle, lysere rækker med mørk tekst, og grønt, når noget er slået til.
/// Penslerne er de samme hele tiden; kun deres farve skiftes, så alt følger med med det samme.
/// </summary>
public static class Theme
{
    /// <param name="Head">Bjælken med sidens navn.</param>
    /// <param name="On">En række, der er slået til.</param>
    /// <param name="Fill">Den fyldte del af en skyder.</param>
    public sealed record Palette(string Id, string Name, string Board, string Card, string Hover, string Line, string Head, string On, string Fill, string Accent,
        string Ink, string TileBack, string TileOff, string TileTrack);

    private const string DarkInk = "#16222B", Done = "#69D38D", Bar = "#6EFF60";

    public static readonly Palette[] All =
    [
        new("black", "Black honey", "#121317", "#24262D", "#31343D", "#3B3E48", "#B97A08", "#1D5A33", "#23693D", "#FFC23A", "#F4F7F9", "#101114", "#303238", "#3A3424"),
        new("popstar", "Pop Star", "#0A1730", "#16305C", "#20417A", "#2A5594", "#1465C8", "#0F6A63", "#1869B6", "#4FE3FF", "#F2FAFF", "#081226", "#27344E", "#1B3A66"),
        new("red", "Red hive", "#D02F1D", "#F56C56", "#FF8572", "#A32113", "#3BB058", Done, Bar, "#E53E4C", DarkInk, "#1B1015", "#3A3034", "#4A262C"),
        new("blue", "Blue hive", "#2C6DB8", "#7DBDF3", "#98CDF9", "#1D4F8C", "#3BB058", Done, Bar, "#3E97FF", DarkInk, "#0E1624", "#2E3644", "#21375A"),
        new("gummy", "Gummy", "#A946C4", "#E99BF2", "#F2B4F8", "#7F2C96", "#12B57C", "#5FE0AF", "#4DFFB4", "#E86BF5", DarkInk, "#1D1024", "#3B3040", "#4C2458"),
        new("honey", "Honey", "#D98A12", "#FFCE57", "#FFDC82", "#A5650A", "#3BB058", Done, Bar, "#FFB51C", DarkInk, "#1A1409", "#3A3526", "#4D3B14"),
        new("precision", "Precision", "#6B3FC0", "#B999F5", "#CBB2F9", "#4C2893", "#3BB058", Done, Bar, "#A468FF", DarkInk, "#151022", "#343044", "#3A2A5C"),
        new("focus", "Focus", "#23783C", "#8FCF9E", "#A7DCB3", "#165427", "#2C6DB8", "#5BF07F", "#B6FF5C", "#2FC65E", DarkInk, "#0D1810", "#2C3830", "#1E4229"),
        new("dark", "Dark", "#232B33", "#3C4852", "#4A5863", "#12181D", "#2A7F42", "#2B7443", "#277A41", "#E53E4C", "#F4F7F9", "#131314", "#333336", "#3C3C40"),
        new("light", "Light", "#3F86BE", "#FFFFFF", "#EEF3F6", "#2C6796", "#3BB058", "#9BE5B3", "#8DF282", "#D42F3D", DarkInk, "#1B1015", "#3A3034", "#4A262C"),
        new("sakura", "Sakura", "#D9638F", "#FFD0DF", "#FFE2EB", "#A8406A", "#4FAE6A", "#9BE5B3", "#8DF282", "#FF7FB0", DarkInk, "#1E0F16", "#3C3036", "#54283B"),
        new("sunset", "Sunset", "#DB5F33", "#FFB78A", "#FFCBA6", "#A03F1B", "#8A3FA0", Done, Bar, "#FF8A4C", DarkInk, "#1D110C", "#3B322E", "#532C1C"),
        new("mint", "Mint", "#24897D", "#A5E5D8", "#BFF0E6", "#17615A", "#2C6DB8", "#74E394", Bar, "#35D6B8", DarkInk, "#0C1917", "#2B3836", "#1C4640"),
        new("ocean", "Ocean", "#0F6A88", "#7FD0E6", "#9BDFF0", "#094558", "#1C4FA0", "#6FE3A0", Bar, "#22C3E6", DarkInk, "#0A171D", "#29363C", "#153F4D"),
        new("royal", "Royal", "#263A85", "#F2D27A", "#F8E09A", "#162354", "#B07C10", Done, Bar, "#FFD24A", DarkInk, "#0F1428", "#2F3346", "#3A3A5C"),
        new("midnight", "Midnight", "#1A2140", "#35406E", "#42508A", "#0D1124", "#5B3FC4", "#2B6F62", "#23665A", "#7C8CFF", "#F2F4FF", "#0B0E1C", "#2B2E40", "#2C3560"),
        new("lava", "Lava", "#2A1512", "#5A2A1E", "#70372A", "#150807", "#CF4A12", "#2F743C", "#2A6C37", "#FF6A1F", "#FFF4EE", "#140A08", "#352B28", "#522313"),
        new("neon", "Neon", "#14141F", "#2C2C42", "#3A3A58", "#050509", "#C2188F", "#0B756C", "#0A6D65", "#00F0FF", "#F4FFFF", "#0A0A12", "#2A2A38", "#1C3D4C"),
        new(Plain.Black, "Black", "#0C0C0E", "#1C1C20", "#28282E", "#2E2E34", "#3A3A42", "#1D5A33", "#23693D", "#FFFFFF", "#F4F7F9", "#0A0A0C", "#2A2A2E", "#34343A"),
        new(Plain.White, "White", "#DDE2E7", "#FFFFFF", "#EEF2F5", "#A9B2BB", "#BFC9D2", "#9BE5B3", "#C9D4DE", "#2F6FEA", DarkInk, "#16181B", "#34383D", "#3A4654"),
    ];

    /// <summary>Hvor tætte tavlerne er. Baggrunden skal kunne ses igennem, men teksten skal stadig være let at læse.</summary>
    public const double Glass = 0.62;

    /// <summary>Farven på de knapper, man trykker på.</summary>
    private static readonly Dictionary<string, string> Keys = new() { ["black"] = "#FFC23A", ["popstar"] = "#4FD8FF", ["red"] = "#FFD047", ["blue"] = "#FFE066", ["gummy"] = "#4DFFC0", ["honey"] = "#FFF3C4", ["precision"] = "#FFB8F0", ["focus"] = "#F2FF7A", ["dark"] = "#FF6470", ["light"] = "#FFB52E", ["sakura"] = "#FF5C98", ["sunset"] = "#FFE07A", ["mint"] = "#FFE27A", ["ocean"] = "#FFD36A", ["royal"] = "#FFD24A", ["midnight"] = "#B9A6FF", ["lava"] = "#FF8A2A", ["neon"] = "#00F0FF", [Plain.Black] = "#E6EAEE", [Plain.White] = "#B4C0CC" };

    public const string OwnId = "own";
    /// <summary>Temaet, man selv blander farverne til.</summary>
    public static Palette Own { get; private set; } = Mix(275, 70, 30, 45);
    public static string OwnKey { get; private set; } = Hex(45, 0.9, 0.62);

    /// <summary>Bygger et helt tema af én farve og en knapfarve. Rækkerne rettes til, så teksten altid kan læses.</summary>
    private static Palette Mix(double hue, double strength, double light, double keys)
    {
        double s = strength / 100, l = light <= 60 ? 0.08 + light / 100 * 0.5 : 0.38 + (light - 60) / 40 * 0.58; bool dark = l < 0.34; string ink = dark ? "#F4F7F9" : DarkInk;
        string Row(double h, double sat, double li) { string c = Hex(h, sat, li); for (int i = 0; i < 40 && Contrast(ink, c) < 4.8; i++) c = Hex(h, sat, li += dark ? -0.015 : 0.015); return c; }
        return new(OwnId, "My colors", Hex(hue, s, l), Row(hue, s * 0.85, dark ? l + 0.11 : Math.Max(0.76, Math.Min(1, l + 0.05))), Row(hue, s * 0.85, dark ? l + 0.17 : 0.84), Hex(hue, s, Math.Max(0.03, l - (l > 0.7 ? 0.2 : 0.1))), Hex(keys, 0.7, l > 0.7 ? 0.72 : 0.36), Row(145, 0.5, dark ? 0.24 : 0.62), Row(keys, 0.7, dark ? 0.3 : 0.62),
            Hex(keys, 0.95, 0.62), ink, Hex(hue, s * 0.5, 0.07), Hex(hue, s * 0.25, 0.2), Hex(hue, s * 0.6, 0.2));
    }

    public static string Hex(double hue, double s, double l)
    {
        double F(double k) { k = (k + hue / 30) % 12; return Math.Clamp(l, 0, 1) - s * Math.Min(l, 1 - l) * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)); }
        return Color.FromRgb((byte)Math.Round(Math.Clamp(F(0), 0, 1) * 255), (byte)Math.Round(Math.Clamp(F(8), 0, 1) * 255), (byte)Math.Round(Math.Clamp(F(4), 0, 1) * 255)).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    public static double Contrast(string a, string b)
    {
        static double Light(Color c) { static double L(byte v) { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); } return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B); }
        double x = Light(Parse(a)), y = Light(Parse(b)); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    /// <summary>Knappens farve og den tekstfarve, der ses bedst på den.</summary>
    public static (string Key, string Ink) KeyOf(string id) { string k = id == OwnId ? OwnKey : Keys.GetValueOrDefault(id, "#FFD047"); return (k, Contrast(k, DarkInk) >= Contrast(k, "#FFFFFF") ? DarkInk : "#FFFFFF"); }

    /// <summary>Overskrifter og menupunkter, kanten om dem og de små skilte i siden.</summary>
    public static readonly SolidColorBrush Text = new(), TextEdge = new(), Sign = new();

    public static readonly SolidColorBrush Key = new(), KeyHover = new(), KeyEdge = new(), KeyInk = new();

    public static readonly SolidColorBrush Board = new(), Card = new(), Hover = new(), Line = new(), Head = new(), On = new(), Fill = new(), Accent = new(), Ink = new(),
        TileBack = new(), TileOff = new(), TileTrack = new();

    /// <summary>Knapperne i MenuStyles henter farverne ved navn i dette bibliotek.</summary>
    private static readonly List<ResourceDictionary> Targets = [];

    static Theme() => Use("black");

    public static Palette Current { get; private set; } = All[0];

    public static void Attach(ResourceDictionary target) { Targets.Add(target); Hand(target); }

    private const string BlackInk = "#050506";

    /// <summary>Er temaet så lyst, at teksten skal være sort?</summary>
    public static bool Bright(Palette p) => Contrast("#FFFFFF", p.Board) < 2;

    private static Color Blend(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    public static void Use(Settings s) { Own = Mix(s.OwnHue, s.OwnStrength, s.OwnLight, s.OwnButtons); double light = 0.62; do OwnKey = Hex(s.OwnButtons, 0.9, light); while (Contrast(OwnKey, DarkInk) < 4.8 && (light += 0.02) < 0.95); Use(s.Theme); }

    public static void Use(string? id)
    {
        var p = Current = id == OwnId ? Own : All.FirstOrDefault(t => t.Id == id) ?? All[0];
        void Set(SolidColorBrush brush, string color) => brush.Color = Parse(color);
        Set(Board, p.Board); Set(Card, p.Card); Set(Hover, p.Hover); Set(Line, p.Line); Set(Head, p.Head); Set(On, p.On); Set(Fill, p.Fill); Set(Accent, p.Accent); Set(Ink, p.Ink);
        Set(TileBack, p.TileBack); Set(TileOff, p.TileOff); Set(TileTrack, p.TileTrack);
        var (key, keyInk) = KeyOf(p.Id); Set(Key, key); Set(KeyInk, keyInk); KeyHover.Color = Blend(Key.Color, System.Windows.Media.Colors.White, 0.3); KeyEdge.Color = Blend(Key.Color, System.Windows.Media.Colors.Black, 0.48);
        bool white = Bright(p); Set(Text, white ? BlackInk : "#FFFFFF"); if (white) { Set(Ink, BlackInk); Set(KeyInk, BlackInk); } Set(TextEdge, white ? "#FFFFFF" : "#262B30"); Set(Sign, white ? "#7A4E00" : "#FFD047");
        foreach (var t in Targets) Hand(t);
    }

    public static Color Parse(string color) => (Color)ColorConverter.ConvertFromString(color);

    private static void Hand(ResourceDictionary target)
    {
        foreach (var (key, brush) in new (string, SolidColorBrush)[] { ("board", Board), ("card", Card), ("hover", Hover), ("line", Line), ("head", Head), ("on", On), ("fill", Fill), ("accent", Accent), ("ink", Ink), ("key", Key), ("keyhover", KeyHover), ("keyedge", KeyEdge), ("keyink", KeyInk), ("text", Text) })
        {
            var copy = new SolidColorBrush(brush.Color); copy.Freeze();
            target[key] = copy;
        }
    }
}
