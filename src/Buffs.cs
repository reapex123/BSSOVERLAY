using System;
using System.Collections.Generic;
using System.IO;
using D = System.Drawing;

namespace BssOverlay;

/// <summary>En buff i rækken øverst i spillet.</summary>
/// <param name="Color">Ikonets baggrundsfarve, når den ikke er tømt.</param>
/// <param name="Duration">Sekunder fra fuld til tom. 0 = vis kun stacks.</param>
/// <param name="MaxStacks">Læses et højere tal, er det en fejllæsning.</param>
/// <param name="Tolerance">Hvor meget farven må afvige, før en række regnes for tømt.</param>
/// <param name="Face">Ikonet er ét dækkende billede (bjørnene), der bare bliver lidt mørkere, efterhånden som tiden går.</param>
/// <param name="Gradient">Baggrunden skifter farve fra top til bund, så hver række sammenlignes med ikonets egen farve.</param>
/// <param name="DrawMin">Så meget skal en farve afvige fra baggrunden, før den er en del af tegningen.</param>
/// <param name="Sticker">Ikonet er en tegning uden fast bund, og tiden kan ikke ses på det. Har den en varighed, starter nedtællingen, når det dukker op.</param>
/// <param name="Linger">Spillet fjerner selv ikonet et øjeblik (mærkerne, når man går ud og ind af dem). Så længe bliver flisen stående.</param>
/// <param name="Hive">Buffen hører kun til den ene slags hive: "red" eller "blue". Tomt = begge.</param>
/// <param name="Most">Ikonet er en måler: fuldt ikon er så mange gange, tomt er x1. Spillet skriver ikke noget tal på det.</param>
/// <param name="Percent">Tallet på ikonet er procent, ikke stacks.</param>
public sealed record BuffDef(string Id, string Label, (int R, int G, int B) Color, double Duration, int MaxStacks, int Tolerance = 28, bool Percent = false, bool DigitsOnIcon = false, int DrawTolerance = 44, bool Face = false, bool Gradient = false, int DrawMin = 60, bool Sticker = false, double Linger = 0, string? Hive = null, double Most = 0)
{
    /// <summary>"x3.4" for en måler, ellers null.</summary>
    public string? Times(BuffState s) => Most > 0 ? "x" + (1 + (Most - 1) * s.Fraction).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : null;

    /// <summary>Der kan stå et tal nederst til højre på ikonet, så dér må tegningen ikke sammenlignes.</summary>
    public bool HasDigits => MaxStacks > 1 || DigitsOnIcon;
}

/// <summary>En rund tæller over hotbaren, fx Scorching Star 22/30.</summary>
public sealed record CounterDef(string Id, string Label, int Max, string? Hive = null);

public static class Catalog
{
    public const string Red = "red", Blue = "blue";
    // Varighederne passer med sekunderne i det overlay, Michael sendte som eksempel (fyldning / sekunder).
    public static readonly BuffDef Precision = new("precision", "Precision", (142, 79, 180), 60, 10, Hive: Red);
    public static readonly BuffDef Focus = new("focus", "Focus", (34, 255, 6), 20, 10);
    public static readonly BuffDef Inspire = new("inspire", "Inspire", (246, 240, 19), 5, 50);
    public static readonly BuffDef Mark = new("mark", "Precise Mark", (234, 234, 230), 0, 9, Linger: 1.6, Hive: Red);
    /// <summary>Målt på to hele forløb: 44,6 sekunder begge gange.</summary>
    public static readonly BuffDef Star = new("star", "Scorch active", (62, 58, 60), 45, 999, Sticker: true, Hive: Red);
    /// <summary>Den blå udgave af Scorching Star. Varer lige så længe (wikien).</summary>
    public static readonly BuffDef PopStar = new("popstar", "Pop Star active", (62, 58, 60), 45, 999, Sticker: true, Hive: Blue);

    public static readonly BuffDef BlueBoost = new("blueboost", "Blue Boost", (144, 255, 142), 15, 20, Hive: Blue);
    public static readonly BuffDef Aura = new("aura", "Balloon Aura", (250, 253, 56), 0, 10, Hive: Blue);

    public static readonly BuffDef[] Buffs =
    [
        Precision, Mark, Inspire, Star,
        new("babylove", "Baby Love", (145, 226, 246), 30, 1),
        new("haste", "Haste", (240, 240, 240), 20, 10),
        new("melody", "Melody", (240, 240, 240), 30, 1),
        Focus,
        new("redboost", "Red Boost", (144, 255, 142), 15, 20, Hive: Red),
        // Varighederne herunder er målt på optagelser fra spillet (pixels tømt pr. sekund). 0 = tømmes ikke på en måde, vi har kunnet måle.
        new("flameheat", "Flame Heat", (232, 26, 6), 20, 1, DigitsOnIcon: true, Hive: Red),
        new("darkheat", "Dark Heat", (143, 79, 180), 0, 99, Hive: Red),
        new("flamefuel", "Flame Fuel", (183, 42, 24), 15, 1, Hive: Red),
        new("rage", "Rage", (235, 132, 11), 45, 20, Tolerance: 14, Gradient: true, Hive: Red),
        new("pollenmark", "Pollen Mark", (61, 113, 59), 0, 9, Linger: 1.6),
        new("honeymark", "Honey Mark", (61, 113, 59), 0, 9, DrawMin: 42, Linger: 1.6),
        new("polar", "Polar Bear", (219, 220, 220), 30, 1, Tolerance: 4, DrawTolerance: 24, Face: true),
        new("motherbear", "Mother Bear", (189, 175, 109), 30, 1, Tolerance: 4, DrawTolerance: 24, Face: true),
        new("sciencebear", "Science Bear", (179, 141, 76), 30, 1, Tolerance: 4, DrawTolerance: 24, Face: true),
        new("blackbear", "Black Bear", (108, 115, 122), 30, 1, Tolerance: 4, DrawTolerance: 24, Face: true),
        new("brownbear", "Brown Bear", (179, 137, 87), 30, 1, Tolerance: 4, DrawTolerance: 24, Face: true),
        new("pandabear", "Panda Bear", (240, 239, 236), 30, 1, Tolerance: 4, DrawTolerance: 24, Face: true),
        new("corruption", "Corruption", (30, 33, 33), 0, 99, Percent: true, DrawTolerance: 78, Sticker: true), // ringen lyser svagere på nogle skærme, og bunden er gennemsigtig
        // Blå hive. Ikonerne er fra wikien og ikke fra en optagelse, så varigheder, der ikke er kendt, står som 0.
        PopStar,
        BlueBoost,
        new("bloat", "Bubble Bloat", (72, 128, 204), 0, 1, Hive: Blue, Most: 6), // fyldt helt op er x6
        Aura,
        new("tide", "Tide", (145, 194, 253), 0, 1, DigitsOnIcon: true, Hive: Blue), // Tidal Surge og Tide Blessing har samme billede
    ];

    public static readonly CounterDef[] Counters =
    [
        new("xflame", "X-Flame", 25, Red),
        new("scorch", "Scorch count", 30, Red),
        new("pop", "Pop count", 30, Blue),
        new("bubblebombs", "Bubble Bombs", 25, Blue),
        new("drain", "Diamond Drain", 30, Blue),
    ];

    /// <summary>Tællere, der ikke har en flise, men som kan forstørres med hver sin lup.</summary>
    public static readonly CounterDef[] Zoomed = [new("starsaw", "Star Saw", 99, Red), new("coconut", "Coconut Combo", 40)];

    public static CounterDef[] ZoomedFor(string hive) => Array.FindAll(Zoomed, c => c.Hive is null || c.Hive == hive);

    /// <summary>De fliser, der betyder mest lige under et boost.</summary>
    public static readonly HashSet<string> BoostSet = ["precision", "mark", "inspire", "haste", "focus", "redboost", "flameheat", "darkheat", "star", "xflame", "scorch", "popstar", "blueboost", "bloat", "aura", "tide", "pop", "bubblebombs", "drain"];

    /// <summary>De buffs, der følges i den slags hive.</summary>
    public static BuffDef[] BuffsFor(string hive) => hive == Blue ? [.. Array.FindAll(Buffs, b => b.Hive == Blue), .. Array.FindAll(Buffs, b => b.Hive is null)] : Array.FindAll(Buffs, b => b.Hive is null || b.Hive == hive);
    public static CounterDef[] CountersFor(string hive) => Array.FindAll(Counters, c => c.Hive is null || c.Hive == hive);
    /// <summary>Tælleren, der starter stjernen.</summary>
    public static string StarCount(string hive) => hive == Blue ? "pop" : "scorch";

    public static Stream IconStream(string id) =>
        typeof(Catalog).Assembly.GetManifestResourceStream(id) ?? throw new InvalidOperationException("Missing icon: " + id);

    /// <summary>Ikonet, som det vises: AI-opskaleret til fire gange størrelsen. Genkendelsen bruger stadig de rigtige pixels.</summary>
    public static Stream BigIconStream(string id) => typeof(Catalog).Assembly.GetManifestResourceStream("big_" + id) ?? IconStream(id);

    public static PixelImage IconPixels(string id)
    {
        using var stream = IconStream(id);
        using var bmp = new D.Bitmap(stream);
        return PixelImage.From(bmp);
    }
}
