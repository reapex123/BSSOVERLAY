using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace BssOverlay;

public sealed class Settings
{
    /// <summary>Hvilken udgave af indstillingerne filen er fra. Mangler den, er filen fra 0.1 eller 0.2.</summary>
    public int Format { get; set; }
    public const int MaxColumns = 12, Newest = 6;
    /// <summary>"red", "blue" eller "white". Bestemmer, hvilke buffs, tællere og beskeder der bruges.</summary>
    public string Hive { get; set; } = Catalog.Red;
    [System.Text.Json.Serialization.JsonIgnore] public bool Blue => Hive == Catalog.Blue;
    [System.Text.Json.Serialization.JsonIgnore] public bool White => Hive == Catalog.White;
    /// <summary>Signalets krav til stjernens tæller. Gummy Star har intet tal, så dér gælder det ikke.</summary>
    [System.Text.Json.Serialization.JsonIgnore] internal int StarNeed => White ? 0 : SmileyScorch;
    /// <summary>Så højt skal stjernens tæller være, før "incoming" siges og vises.</summary>
    [System.Text.Json.Serialization.JsonIgnore] internal int IncomingAt => White ? 65 : VoiceIncomingAt;
    /// <summary>Signalet venter på hivens egen stjerne. Kun i blå og hvid.</summary>
    [System.Text.Json.Serialization.JsonIgnore] internal BuffDef? WaitsFor => Blue && SmileyPopStar ? Catalog.PopStar : White && SmileyGummyStar ? Catalog.GummyStar : null;
    /// <summary>Temaet i den af rød og blå, man ikke bruger lige nu, så hver hive husker sit eget. I hvid hive er det den blås.</summary>
    public string OtherTheme { get; set; } = "popstar";
    /// <summary>Den hvide hives tema. Bruger man hvid lige nu, ligger den rødes her imens.</summary>
    public string WhiteTheme { get; set; } = "gummy";
    /// <summary>Spørg om hiven, hver gang BSS Boost Overlay åbner.</summary>
    public bool AskHive { get; set; } = false;
    public bool ShowOverlay { get; set; } = true;
    public bool Demo { get; set; }
    public bool HideInactive { get; set; } = true;
    /// <summary>Id'er på fliser, der er slået fra.</summary>
    public HashSet<string> Hidden { get; set; } = [];
    public double TileSize { get; set; } = 110;
    public double Opacity { get; set; } = 0.95;
    /// <summary>Hvor tæt flisernes mørke bund er, 0-100. Logo, tal og kant er altid helt tydelige.</summary>
    public double TileBack { get; set; } = 100;
    public int Columns { get; set; } = 2;
    public double WarnPercent { get; set; } = 20;
    public double? TilesLeft { get; set; }
    public double? TilesTop { get; set; }
    /// <summary>Fliser, der er trukket ud af gruppen og har deres egen plads.</summary>
    public Dictionary<string, TileSpot> TilePlaces { get; set; } = [];

    /// <summary>Sandt: signalet følger det sammenlagte pollen-boost. Falsk: brugerens egne krav herunder.</summary>
    public bool SmileyAuto { get; set; } = true;
    public int SmileyBoost { get; set; } = 20;
    /// <summary>Signalet kræver, at der ligger en Smiley på fieldet.</summary>
    public bool SmileyOnField { get; set; } = true;
    // Egne krav: 0 betyder, at buffen ikke kræves.
    public bool ShowSmiley { get; set; } = true;
    public int SmileyInspire { get; set; } = 2;
    public int SmileyPrecision { get; set; } = 10;
    public int SmileyFocus { get; set; }
    public int SmileyScorch { get; set; }
    // Kun i blå hive.
    public int SmileyBlueBoost { get; set; }
    /// <summary>Signalet venter, til Pop Star er i gang.</summary>
    public bool SmileyPopStar { get; set; }
    // Kun i hvid hive.
    public bool SmileyGummyStar { get; set; }
    public double BannerSize { get; set; } = 100;
    /// <summary>Blå og hvid hive: "Pop Star incoming" eller "Gummy Star incoming" og "Coconut incoming" på skærmen.</summary>
    public bool ShowIncoming { get; set; } = true;
    public bool SignalPop { get; set; } = true;
    public bool SignalGummy { get; set; } = true;
    /// <summary>Rød hive: sig til ved X-Flame, så man rammer flammerne med sin Dark Scythe og får Dark Flames.</summary>
    public bool SignalDark { get; set; } = true;
    public int DarkAt { get; set; } = 22;
    public bool SignalCoconut { get; set; } = true;
    public double SignalSize { get; set; } = 100;
    public double? SignalLeft { get; set; }
    public double? SignalTop { get; set; }
    public double? BannerLeft { get; set; }
    public double? BannerTop { get; set; }

    // Luppen på honning og pollen.
    public bool ShowRate { get; set; } = true;
    public bool RateSharp { get; set; } = true;
    public bool RateHoney { get; set; } = true;
    public bool RatePollen { get; set; } = true;
    public int RateZoom { get; set; } = 250;
    public int RateWidth { get; set; } = ZoomSpec.Whole.Width;
    public int RateHeight { get; set; } = ZoomSpec.Whole.Height;
    public int RateMoveX { get; set; }
    public int RateMoveY { get; set; }
    public double? RateLeft { get; set; }
    public double? RateTop { get; set; }
    public double? PollenLeft { get; set; }
    public double? PollenTop { get; set; }

    // Lupperne på Star Saw og Coconut Combo.
    public bool ShowStarSaw { get; set; } = true;
    public bool ShowCoconut { get; set; } = true;
    /// <summary>Kun i blå hive, hvor Pop Star har Star Saws plads.</summary>
    public bool ShowPop { get; set; } = true;
    public int PopZoom { get; set; } = 250;
    public double? PopLeft { get; set; }
    public double? PopTop { get; set; }
    /// <summary>Kun i hvid hive, hvor Gummy Star står ved siden af Star Saw og Coconut.</summary>
    public bool ShowGummy { get; set; } = true;
    public int GummyZoom { get; set; } = 250;
    public double? GummyLeft { get; set; }
    public double? GummyTop { get; set; }
    /// <summary>Den første af de to runde lupper: Star Saw i rød hive og Pop Star i blå. Har man ikke flyttet Pop Star, står den, hvor Star Saw stod.</summary>
    internal (double? Left, double? Top, int Zoom) FirstLens => Blue ? (PopLeft ?? StarSawLeft, PopTop ?? StarSawTop, PopZoom) : (StarSawLeft, StarSawTop, StarSawZoom);
    public int StarSawZoom { get; set; } = 250;
    public int CoconutZoom { get; set; } = 250;
    public double? StarSawLeft { get; set; }
    public double? StarSawTop { get; set; }
    public double? CoconutLeft { get; set; }
    public double? CoconutTop { get; set; }

    // Lupperne på Stinger og Field Boost, som følger ikonet rundt i buff-rækken.
    public bool ShowStinger { get; set; } = true;
    public bool ShowFieldBoost { get; set; } = true;
    public int StingerZoom { get; set; } = 250;
    public int FieldBoostZoom { get; set; } = 250;
    public double? StingerLeft { get; set; }
    public double? StingerTop { get; set; }
    public double? FieldBoostLeft { get; set; }
    public double? FieldBoostTop { get; set; }
    public bool ShowSmoothie { get; set; } = true;
    public bool ShowPurple { get; set; } = true;
    public int SmoothieZoom { get; set; } = 250;
    public int PurpleZoom { get; set; } = 250;
    public double? SmoothieLeft { get; set; }
    public double? SmoothieTop { get; set; }
    public double? PurpleLeft { get; set; }
    public double? PurpleTop { get; set; }
    /// <summary>De fields, der skal følges. Tom betyder alle, og så er det altid det højeste boost, der vises.</summary>
    public HashSet<string> BoostFields { get; set; } = [];

    /// <summary>Tæl al den wax, der kommer i spillets beskeder.</summary>
    public bool TrackWax { get; set; } = true;
    public bool ShowWax { get; set; } = true;
    public double WaxSize { get; set; } = 100;
    public double? WaxLeft { get; set; }
    public double? WaxTop { get; set; }

    /// <summary>Timere for dispensere: om de er slået til, og hvilke der vises.</summary>
    public bool ShowTimers { get; set; }
    public HashSet<string> TimerItems { get; set; } = [.. TimerBoard.Usual];
    public double TimerSize { get; set; } = 100;
    public double? TimerLeft { get; set; }
    public double? TimerTop { get; set; }

    /// <summary>Tæl alle andre ting, og hvilke af dem der vises.</summary>
    public bool TrackMacro { get; set; } = true;
    public HashSet<string> MacroItems { get; set; } = ["Blueberry", "Strawberry", "Pineapple", "Sunflower Seed", "Royal Jelly", "Ticket", "Gingerbread Bear", "Snowflake"];
    public bool ShowMacro { get; set; } = true;
    public double MacroSize { get; set; } = 100;
    public double? MacroLeft { get; set; }
    public double? MacroTop { get; set; }

    // 45° turn: de to taster, brugeren har valgt, som Windows-numre. 0 er ingen.
    public int TurnLeftKey { get; set; }
    public int TurnRightKey { get; set; }

    // Hotbar macro: slottet, der skal trykkes på (1-7, 0 er ikke valgt) og sekunder mellem hvert tryk. Om den er tændt, gemmes aldrig.
    public int AutoStingerSlot { get; set; }
    public int AutoStingerEvery { get; set; } = 10;
    public double? AutoStingerLeft { get; set; }
    public double? AutoStingerTop { get; set; }

    // Boost-måleren.
    public bool ShowBoost { get; set; } = true;
    public double BoostSize { get; set; } = 100;
    public double? BoostLeft { get; set; }
    public double? BoostTop { get; set; }

    // Prisvinduet.
    public double? PriceLeft { get; set; }
    public double? PriceTop { get; set; }
    public double PriceWidth { get; set; } = 460;
    public double PriceHeight { get; set; } = 600;

    // Stemmen.
    public bool Voice { get; set; } = true;
    public bool VoicePrecision { get; set; } = true;
    /// <summary>Sig "Precision" igen hvert tredje sekund, til den er fornyet eller væk.</summary>
    public bool VoicePrecisionRepeat { get; set; } = true;
    public bool VoiceCoconut { get; set; } = true;
    /// <summary>Hver 40. kokosnød er en combo. 35 er altså fem før.</summary>
    public int VoiceCoconutAt { get; set; } = 35;
    public bool VoiceBombs { get; set; } = true;
    public bool VoiceDrain { get; set; } = true;
    public bool VoiceAura { get; set; } = true;
    public bool VoiceStar { get; set; } = true;
    public bool VoiceStarEnding { get; set; } = true;
    public bool VoiceIncoming { get; set; } = true;
    /// <summary>Så højt skal Scorch-tælleren være, før "Scorch incoming" siges.</summary>
    public int VoiceIncomingAt { get; set; } = 25;
    public int VoiceSeconds { get; set; } = 10;
    public double VoiceVolume { get; set; } = 80;

    public string Theme { get; set; } = "black";
    /// <summary>Ens eget tema: farve (0-359), styrke og lys (0-100) og knappernes farve (0-359).</summary>
    public int OwnHue { get; set; } = 275;
    public int OwnStrength { get; set; } = 70;
    public int OwnLight { get; set; } = 30;
    public int OwnButtons { get; set; } = 45;
    /// <summary>Navnet på brugerens egen baggrund, "masks" for de tre masker, "scene:" og et tema for det temas billede, eller tomt for det, der hører til temaet.</summary>
    public string? Background { get; set; }

    private static string PathIn(string folder) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), folder, "settings.json");
    internal static string FilePath => PathIn("BSS Boost Overlay");
    /// <summary>Fra dengang programmet hed BSS-Overlay. Læses, hvis der ikke er en ny fil, men ændres aldrig.</summary>
    private static string OldPath => PathIn("BSS-Overlay");

    public static Settings Load()
    {
        try
        {
            string path = File.Exists(FilePath) ? FilePath : OldPath;
            if (File.Exists(path))
            {
                var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) ?? new Settings();
                s.Hidden ??= [];
                if (s.Format < 3)
                {
                    // Udgave 0.1 havde to store fliser i én kolonne. Med 18 fliser ville de dække spillet.
                    if (s.TileSize == 112) s.TileSize = 72;
                    if (s.Columns == 1) s.Columns = 2;
                    s.Format = 3;
                }
                if (s.Format < 4)
                {
                    // 0.4 har fire fliser mere. Brug flere kolonner, så rækken ikke vokser ned over spillets hotbar.
                    int rows = (20 + s.Columns - 1) / s.Columns, old = s.Columns, all = Catalog.BuffsFor(s.Hive).Length + Catalog.CountersFor(s.Hive).Length;
                    while (s.Columns >= 5 && s.Columns < MaxColumns && (all + s.Columns - 1) / s.Columns > rows) s.Columns++;
                    if (s.TilesLeft is { } left) s.TilesLeft = Math.Max(0, left - (s.Columns - old) * s.TileSize / 2);
                    s.Format = 4;
                }
                s.StartBlack();
                s.Clamp();
                return s;
            }
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            // En ødelagt indstillingsfil må ikke forhindre programmet i at starte. Den gemmes ved siden af.
            try { if (e is JsonException && !TestMode && File.Exists(FilePath)) File.Copy(FilePath, FilePath + ".unreadable", true); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
        }
        return new Settings { Format = Newest };
    }

    /// <summary>2.7 starter sort. Har man aldrig valgt et andet tema end det, der fulgte med, skiftes der én gang. Man kan altid vælge det gamle igen.</summary>
    internal void StartBlack()
    {
        if (Format >= Newest) return;
        string red = Blue ? OtherTheme : Theme, blue = Blue ? Theme : OtherTheme;
        if (Format < 5)
        {
            MacroItems ??= []; MacroItems.Add("Gingerbread Bear"); MacroItems.Add("Snowflake"); // nye i 2.7
            if (red == "red") red = "black";
        }
        // Den blå side har sit eget Pop Star-tema.
        if (blue is "blue" or "black") blue = "popstar";
        (Theme, OtherTheme) = Blue ? (blue, red) : (red, blue); Format = Newest;
    }

    /// <summary>Fælles for alle profiler: om fliserne er tændt lige nu, og om demoen kører.</summary>
    private static readonly string[] Shared = [nameof(Format), nameof(AskHive), nameof(ShowOverlay), nameof(Demo), nameof(TurnLeftKey), nameof(TurnRightKey), nameof(AutoStingerSlot), nameof(AutoStingerEvery), nameof(PriceLeft), nameof(PriceTop), nameof(PriceWidth), nameof(PriceHeight), nameof(TrackWax), nameof(TrackMacro)];

    /// <summary>Overtager en profils indstillinger. Alle vinduer kigger på det samme objekt, så det er indholdet, der skiftes.</summary>
    public void CopyFrom(Settings other)
    {
        foreach (var p in typeof(Settings).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            if (p.CanWrite && !Shared.Contains(p.Name)) p.SetValue(this, p.GetValue(other));
        Hidden = [.. other.Hidden]; TilePlaces = new(other.TilePlaces ?? []); BoostFields = [.. other.BoostFields ?? []]; MacroItems = [.. other.MacroItems ?? []]; TimerItems = [.. other.TimerItems ?? []];
    }

    /// <summary>Skifter hive. Temaerne bytter plads, så hver hive beholder sit eget.</summary>
    public void UseHive(string hive)
    {
        if (hive == Hive) return;
        var (red, blue, white) = Blue ? (OtherTheme, Theme, WhiteTheme) : White ? (WhiteTheme, OtherTheme, Theme) : (Theme, OtherTheme, WhiteTheme);
        Hive = hive; (Theme, OtherTheme, WhiteTheme) = Blue ? (blue, red, white) : White ? (white, blue, red) : (red, blue, white);
    }

    /// <summary>Holder alle tal inden for det, menuen kan vise.</summary>
    public void Clamp()
    {
        var s = this;
        if (!Catalog.Hives.Contains(s.Hive)) s.Hive = Catalog.Red;
        if (Themes.All(t => t != s.Theme)) s.Theme = s.Blue ? "popstar" : s.White ? "gummy" : "black";
        if (Themes.All(t => t != s.OtherTheme)) s.OtherTheme = s.Blue ? "black" : "popstar";
        if (Themes.All(t => t != s.WhiteTheme)) s.WhiteTheme = s.White ? "black" : "gummy";
        s.OwnHue = Math.Clamp(s.OwnHue, 0, 359); s.OwnStrength = Math.Clamp(s.OwnStrength, 0, 100); s.OwnLight = Math.Clamp(s.OwnLight, 0, 100); s.OwnButtons = Math.Clamp(s.OwnButtons, 0, 359);
        s.RateZoom = Math.Clamp(s.RateZoom, 100, 600);
        s.StarSawZoom = Math.Clamp(s.StarSawZoom, 100, 600); s.CoconutZoom = Math.Clamp(s.CoconutZoom, 100, 600); s.PopZoom = Math.Clamp(s.PopZoom, 100, 600); s.GummyZoom = Math.Clamp(s.GummyZoom, 100, 600);
        s.TileBack = Math.Clamp(s.TileBack, 0, 100);
        s.SmileyBoost = Math.Clamp(s.SmileyBoost, 2, 100);
        s.VoiceIncomingAt = Math.Clamp(s.VoiceIncomingAt, 15, 29); s.VoiceCoconutAt = Math.Clamp(s.VoiceCoconutAt, 20, 39); s.DarkAt = Math.Clamp(s.DarkAt, 15, 24);
        if (!CameraTurn.Usable(s.TurnLeftKey)) s.TurnLeftKey = 0;
        if (!CameraTurn.Usable(s.TurnRightKey) || s.TurnRightKey == s.TurnLeftKey) s.TurnRightKey = 0;
        if (s.AutoStingerSlot is < 0 or > StingerMacro.Slots) s.AutoStingerSlot = 0;
        s.AutoStingerEvery = Math.Clamp(s.AutoStingerEvery, StingerMacro.Shortest, StingerMacro.Longest);
        s.PriceWidth = Math.Clamp(s.PriceWidth, 340, 1600); s.PriceHeight = Math.Clamp(s.PriceHeight, 320, 1600);
        s.StingerZoom = Math.Clamp(s.StingerZoom, 100, 600); s.FieldBoostZoom = Math.Clamp(s.FieldBoostZoom, 100, 600); s.SmoothieZoom = Math.Clamp(s.SmoothieZoom, 100, 600); s.PurpleZoom = Math.Clamp(s.PurpleZoom, 100, 600);
        s.RateWidth = Math.Clamp(s.RateWidth, 20, 300); s.RateHeight = Math.Clamp(s.RateHeight, 10, 60);
        s.RateMoveX = Math.Clamp(s.RateMoveX, -200, 100); s.RateMoveY = Math.Clamp(s.RateMoveY, -20, 40);
        s.VoiceSeconds = Math.Clamp(s.VoiceSeconds, 3, 30);
        // På 1 kan den næsten ikke høres. Helt fra er 0, og det gør man med knappen, så man ikke undrer sig over en stemme, der er tændt og tavs.
        s.VoiceVolume = s.VoiceVolume <= 0 ? 80 : Math.Clamp(s.VoiceVolume, 1, 100);
        s.TileSize = Math.Clamp(s.TileSize, 50, 160);
        s.Opacity = Math.Clamp(s.Opacity, 0.3, 1);
        s.Columns = Math.Clamp(s.Columns, 1, MaxColumns);
        s.WarnPercent = Math.Clamp(s.WarnPercent, 0, 50);
        s.BannerSize = Math.Clamp(s.BannerSize, 50, 200); s.SignalSize = Math.Clamp(s.SignalSize, 50, 200); s.BoostSize = Math.Clamp(s.BoostSize, 50, 200); s.WaxSize = Math.Clamp(s.WaxSize, 50, 200); s.MacroSize = Math.Clamp(s.MacroSize, 50, 200); s.TimerSize = Math.Clamp(s.TimerSize, 50, 200);
        s.TimerItems ??= []; s.TimerItems.RemoveWhere(i => TimerBoard.All.All(t => t.Name != i));
        s.MacroItems ??= []; s.MacroItems.RemoveWhere(i => string.IsNullOrWhiteSpace(i) || i.Length > 40);
        s.SmileyInspire = Math.Clamp(s.SmileyInspire, 0, 10);
        s.SmileyPrecision = Math.Clamp(s.SmileyPrecision, 0, 10);
        s.SmileyFocus = Math.Clamp(s.SmileyFocus, 0, 10);
        s.SmileyScorch = Math.Clamp(s.SmileyScorch, 0, 30); s.SmileyBlueBoost = Math.Clamp(s.SmileyBlueBoost, 0, 10);
        s.TilePlaces ??= []; foreach (var (id, spot) in s.TilePlaces.ToArray()) if (spot is null || (!Catalog.Buffs.Any(b => b.Id == id) && !Catalog.Counters.Any(c => c.Id == id))) s.TilePlaces.Remove(id);
        s.BoostFields ??= []; s.BoostFields.RemoveWhere(f => !FieldBoosts.Names.Contains(f));
        s.Hidden.RemoveWhere(id => !Catalog.Buffs.Any(b => b.Id == id) && !Catalog.Counters.Any(c => c.Id == id));
    }

    private static readonly string[] Themes = [.. BssOverlay.Theme.All.Select(t => t.Id), BssOverlay.Theme.OwnId];

    /// <summary>Test må aldrig røre brugerens rigtige indstillinger.</summary>
    internal static bool TestMode;

    public void Save()
    {
        if (TestMode) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            // Først i en ny fil. Går pc'en i sort midt i det hele, er den gamle der stadig.
            File.WriteAllText(FilePath + ".new", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(FilePath + ".new", FilePath, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Indstillingerne huskes så bare ikke til næste gang.
        }
    }
}
