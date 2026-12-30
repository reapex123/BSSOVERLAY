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
/// <param name="Hive">Buffen hører kun til den eller de slags hive, der står her: "red", "blue" eller "red white". Tomt = alle.</param>
/// <param name="Most">Ikonet er en måler: fuldt ikon er så mange gange, tomt er x1. Spillet skriver ikke noget tal på det.</param>
/// <param name="Grey">Tegningen er helt uden farve (bladene), så et farvet ikon med samme form er noget andet.</param>
/// <param name="Percent">Tallet på ikonet er procent, ikke stacks.</param>
public sealed record BuffDef(string Id, string Label, (int R, int G, int B) Color, double Duration, int MaxStacks, int Tolerance = 28, bool Percent = false, bool DigitsOnIcon = false, int DrawTolerance = 44, bool Face = false, bool Gradient = false, int DrawMin = 60, bool Sticker = false, double Linger = 0, string? Hive = null, double Most = 0, bool Grey = false)
{
    /// <summary>"x3.4" for en måler, ellers null.</summary>
    public string? Times(BuffState s) => Most > 0 ? "x" + (1 + (Most - 1) * s.Fraction).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : null;

    /// <summary>Tegningen er lys: Pop Star og Gummy Star, og ikke rød som Scorching Star.</summary>
    public bool Pale => Hive is Catalog.Blue or Catalog.White or Catalog.BlueWhite;

    /// <summary>Der kan stå et tal nederst til højre på ikonet, så dér må tegningen ikke sammenlignes.</summary>
    public bool HasDigits => MaxStacks > 1 || DigitsOnIcon;
}

/// <summary>En rund tæller over hotbaren, fx Scorching Star 22/30.</summary>
/// <param name="Off">Så meget må en farve afvige. Gummy Star er tegnet efter en video, så den får lidt mere plads end dem, der er taget fra spillet.</param>
/// <param name="Need">Så stor en del af ikonet skal passe.</param>
/// <param name="Own">Symbolet er alt det, der ikke er den olivengrønne bund, uanset farve.</param>
/// <param name="Ready">Spillet skriver ikke noget tal på den. Den lyser, når den er klar, og så regnes den for fuld.</param>
public sealed record CounterDef(string Id, string Label, int Max, string? Hive = null, int Off = 50, double Need = 0.7, bool Own = false, bool Ready = false);

public static class Catalog
{
    public const string Red = "red", Blue = "blue", White = "white";
    /// <summary>Hører til i både rød og hvid hive, fx Precision og Star Saw.</summary>
    private const string RedWhite = "red white";
    /// <summary>Hører til i både blå og hvid hive: Balloon Aura.</summary>
    internal const string BlueWhite = "blue white";
    public static readonly string[] Hives = [Red, Blue, White];
    /// <summary>Hører en buff eller tæller med det her mærke til i hiven?</summary>
    public static bool Fits(string? mark, string hive) => mark is null || mark == hive || (mark == RedWhite && hive is Red or White) || (mark == BlueWhite && hive is Blue or White);
    /// <summary>Hører tælleren til i hiven, enten som flise eller med sin egen lup?</summary>
    public static bool Shown(string id, string hive) => Array.Exists(Counters, c => c.Id == id && Fits(c.Hive, hive)) || Array.Exists(Zoomed, c => c.Id == id && Fits(c.Hive, hive));
    // Varighederne passer med sekunderne i det overlay, Michael sendte som eksempel (fyldning / sekunder).
    public static readonly BuffDef Precision = new("precision", "Precision", (142, 79, 180), 60, 10, Hive: RedWhite);
    public static readonly BuffDef Focus = new("focus", "Focus", (34, 255, 6), 20, 10);
    public static readonly BuffDef Inspire = new("inspire", "Inspire", (246, 240, 19), 5, 50);
    public static readonly BuffDef Mark = new("mark", "Precise Mark", (234, 234, 230), 0, 9, Linger: 1.6, Hive: RedWhite);
    /// <summary>Målt på to hele forløb: 44,6 sekunder begge gange.</summary>
    public static readonly BuffDef Star = new("star", "Scorch active", (62, 58, 60), 45, 999, Sticker: true, Hive: Red);
    /// <summary>Den blå udgave af Scorching Star. Varer lige så længe (wikien).</summary>
    public static readonly BuffDef PopStar = new("popstar", "Pop Star active", (62, 58, 60), 45, 999, Sticker: true, Hive: Blue);

    /// <summary>Den hvide udgave: kommer ved den 75. Gumdrop og varer også 45 sekunder (wikien). Tallet på ikonet vokser med den goo, man samler, op til 100.
    /// Målt i videoer fra spillet: bunden er lys lyserød og tømmes oppefra som på de andre buffs, 4 rækker på 4 sekunder.</summary>
    public static readonly BuffDef GummyStar = new("gummystar", "Gummy Star active", (206, 184, 200), 45, 100, Tolerance: 36, DrawTolerance: 46, DrawMin: 42, Hive: White);
    /// <summary>Gummyballer: kuglen lades op med goo og sendes af sted ved 1000 (wikien). Farver og form er målt i en video fra spillet.</summary>
    public static readonly BuffDef Gummyball = new("gummyball", "Gummyball", (92, 250, 200), 12, 1000, Tolerance: 54, DrawTolerance: 50, Hive: White);
    /// <summary>Det, kuglen har ramt, mens den triller. x11 goo ved 1000.</summary>
    public static readonly BuffDef GummyCombo = new("gummycombo", "Gummyball Combo", (104, 244, 203), 8, 1000, Tolerance: 54, DrawTolerance: 50, Hive: White);

    public static readonly BuffDef BlueBoost = new("blueboost", "Blue Boost", (144, 255, 142), 15, 20, Hive: Blue);
    public static readonly BuffDef Aura = new("aura", "Balloon Aura", (250, 253, 56), 0, 10, Hive: BlueWhite);
    // Resten af det, de hvide guides siger, man skal holde øje med. Ikonerne er rigtige pixels fra spillet.
    public static readonly BuffDef WhiteBoost = new("whiteboost", "White Boost", (144, 255, 142), 15, 10, Hive: White);
    public static readonly BuffDef CoconutCombo = new("coconutcombo", "Coconut Combo", (62, 58, 60), 0, 100, DrawTolerance: 52, Sticker: true, Hive: White);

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
        PopStar, GummyStar, Gummyball, GummyCombo, WhiteBoost, CoconutCombo,
        new("cloudboost", "Cloud Boost", (168, 173, 186), 8, 1, DrawTolerance: 46, DrawMin: 46, Hive: White),
        new("stinger", "Stinger", (255, 0, 0), 30, 1, Hive: White),
        new("whitepetal", "White Petal", (192, 199, 201), 0, 100, DrawTolerance: 40, DrawMin: 34, Sticker: true, Hive: White, Grey: true), // bunden er gennemsigtig, så tiden kan ikke læses
        new("blackpetal", "Black Petal", (192, 199, 201), 0, 100, DrawTolerance: 40, Sticker: true, Hive: White, Grey: true),
        new("guidingstar", "Guiding Star", (62, 58, 60), 0, 1, DrawTolerance: 48, Sticker: true, Hive: White),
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
        new("gummy", "Gummy Star ready", 75, White, 60, 0.66, Own: true, Ready: true),
        new("gummymorph", "Gummy Morph", 30, White, 60, 0.66, Own: true), // 30 gumdrops, eller 10 tokens fra Gummy Bee
        new("coconut", "Coconut count", 40, White),
        new("starsaw", "Star Saw", 3, White),
        new("inspirecoco", "Inspire Coconuts", 5, White, Own: true),
        new("petalstorm", "Petal Storm", 30, White, Own: true),
    ];

    /// <summary>Tællere, der ikke har en flise, men som kan forstørres med hver sin lup.</summary>
    public static readonly CounterDef[] Zoomed = [new("starsaw", "Star Saw", 99, RedWhite), new("coconut", "Coconut Combo", 40)];

    public static CounterDef[] ZoomedFor(string hive) => Array.FindAll(Zoomed, c => Fits(c.Hive, hive));

    /// <summary>De fliser, der betyder mest lige under et boost.</summary>
    public static readonly HashSet<string> BoostSet = ["precision", "mark", "inspire", "haste", "focus", "redboost", "flameheat", "darkheat", "star", "xflame", "scorch", "popstar", "gummystar", "gummy", "gummyball", "gummycombo", "whiteboost", "coconutcombo", "gummymorph", "coconut", "starsaw", "whitepetal", "blueboost", "bloat", "aura", "tide", "pop", "bubblebombs", "drain"];

    /// <summary>De buffs, der følges i den slags hive.</summary>
    public static BuffDef[] BuffsFor(string hive) => hive == Blue ? [.. Array.FindAll(Buffs, b => b.Hive is not null && Fits(b.Hive, Blue)), .. Array.FindAll(Buffs, b => b.Hive is null)] : hive == White ? [.. Array.FindAll(Buffs, b => b.Hive == White), .. Array.FindAll(Buffs, b => b.Hive != White && Fits(b.Hive, hive))] : Array.FindAll(Buffs, b => Fits(b.Hive, hive));
    public static CounterDef[] CountersFor(string hive) => Array.FindAll(Counters, c => Fits(c.Hive, hive));
    /// <summary>Tælleren, der starter stjernen.</summary>
    public static string StarCount(string hive) => hive == Blue ? "pop" : hive == White ? "gummy" : "scorch";
    /// <summary>Hivens egen stjerne.</summary>
    public static BuffDef StarOf(string hive) => hive == Blue ? PopStar : hive == White ? GummyStar : Star;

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
