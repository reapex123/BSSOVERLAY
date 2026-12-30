using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace BssOverlay;

/// <summary>
/// Profiler: flere sæt indstillinger, man kan skifte imellem. Den aktive profil følger altid med det, man ændrer.
/// Ligger i sin egen fil, så de gamle indstillinger ikke røres.
/// </summary>
public sealed class ProfileStore
{
    public const int Max = 6, MaxName = 18;

    public sealed class Profile
    {
        public string Name { get; set; } = "";
        public Settings Data { get; set; } = new();
    }

    public List<Profile> All { get; set; } = [];
    public int Active { get; set; }

    private string? _path;
    private static string UserPath => Path.Combine(Path.GetDirectoryName(Settings.FilePath)!, "profiles.json");

    /// <param name="live">De indstillinger, programmet kører med. De er altid nyere end kopien i den aktive profil.</param>
    public static ProfileStore Load(Settings live, string? path = null)
    {
        path ??= Settings.TestMode ? null : UserPath;
        ProfileStore? store = null;
        try { if (File.Exists(path)) store = JsonSerializer.Deserialize<ProfileStore>(File.ReadAllText(path)); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            // Kan filen ikke læses, gemmes den ved siden af, før der skrives en ny.
            try { File.Copy(path!, path + ".unreadable", true); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { path = null; }
        }
        store ??= new ProfileStore();
        store._path = path;
        store.All = (store.All ?? []).Where(p => p?.Data is not null).Take(Max).ToList();
        foreach (var p in store.All) { p.Data.Hidden ??= []; p.Data.StartBlack(); p.Data.Clamp(); p.Name = Clean(p.Name, "Profile"); }
        if (store.All.Count == 0) store.All.Add(new Profile { Name = "My setup", Data = new Settings { Format = Settings.Newest } });
        store.Active = Math.Clamp(store.Active, 0, store.All.Count - 1);
        store.Keep(live);
        return store;
    }

    public static string Clean(string? name, string fallback)
    {
        name = (name ?? "").Trim();
        return name.Length == 0 ? fallback : name.Length > MaxName ? name[..MaxName].TrimEnd() : name;
    }

    /// <summary>Lægger det, man har ændret, ind i den aktive profil.</summary>
    public void Keep(Settings live) => All[Active].Data.CopyFrom(live);

    public void Use(int index, Settings live)
    {
        if (index < 0 || index >= All.Count || index == Active) return;
        Keep(live);
        Active = index;
        live.CopyFrom(All[index].Data);
    }

    /// <summary>En ny profil starter som en kopi af den, man står i.</summary>
    public bool Add(Settings live)
    {
        if (All.Count >= Max) return false;
        Keep(live);
        int n = 2; while (All.Any(p => p.Name == "Profile " + n)) n++;
        var copy = new Settings { Format = Settings.Newest }; copy.CopyFrom(live);
        All.Add(new Profile { Name = "Profile " + n, Data = copy });
        Active = All.Count - 1;
        return true;
    }

    /// <summary>Sletter den aktive profil og skifter til den før. Den sidste kan ikke slettes.</summary>
    public bool RemoveActive(Settings live)
    {
        if (All.Count < 2) return false;
        All.RemoveAt(Active);
        Active = Math.Max(0, Active - 1);
        live.CopyFrom(All[Active].Data);
        return true;
    }

    /// <summary>En profil som fil, man kan sende til andre.</summary>
    private sealed class Shared
    {
        /// <summary>Kendetegn, så en tilfældig fil ikke bliver læst som en profil.</summary>
        public int OverlayProfile { get; set; }
        public string Name { get; set; } = "";
        public Settings? Data { get; set; }
        public byte[]? Picture { get; set; }
    }

    public const string Extension = ".bbo";
    private const long MaxFile = 40_000_000;

    /// <summary>Gemmer den aktive profil som en fil. Der er kun indstillinger og baggrundsbilledet i den, intet om pc'en eller brugeren.</summary>
    public bool Export(Settings live, string path)
    {
        Keep(live);
        try
        {
            var data = new Settings(); data.CopyFrom(All[Active].Data); data.Format = Settings.Newest;
            var picture = Backgrounds.Ready(data.Background) ? null : Backgrounds.Bytes(data.Background); if (!Backgrounds.Ready(data.Background)) data.Background = null;
            File.WriteAllText(path, JsonSerializer.Serialize(new Shared { OverlayProfile = 1, Name = All[Active].Name, Data = data, Picture = picture }, new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return false; }
    }

    /// <summary>Henter en profil fra en fil og tager den i brug. Den lægges altid til som en ny, så ens egne ikke overskrives.</summary>
    /// <returns>Null, når det gik godt; ellers hvad der er galt.</returns>
    public string? Import(Settings live, string path)
    {
        if (All.Count >= Max) return $"You already have {Max} profiles. Delete one first, then import again.";
        Shared? file = null;
        try { if (new FileInfo(path).Length <= MaxFile) file = JsonSerializer.Deserialize<Shared>(File.ReadAllText(path)); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
        if (file is not { OverlayProfile: > 0, Data: { } data }) return "That file is not an BSS Boost Overlay profile.";

        // Filen kommer fra en anden, så alt i den holdes inden for det, menuen selv kan lave.
        data.Hidden ??= []; data.Clamp(); data.Format = Settings.Newest; if (!Backgrounds.Ready(data.Background)) data.Background = null;
        data.VoiceVolume = live.VoiceVolume; // hvor højt man hører, er ens eget
        if (file.Picture is { Length: > 0 } picture)
        {
            string temp = Path.Combine(Path.GetTempPath(), "bbo_" + Guid.NewGuid().ToString("N") + ".img");
            try { File.WriteAllBytes(temp, picture); data.Background = Backgrounds.Import(temp); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // så bruges den sorte bikage
            finally { try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
        }
        Keep(live);
        string name = Clean(new string((file.Name ?? "").Where(c => !char.IsControl(c)).ToArray()), "Imported"), unique = name;
        for (int n = 2; All.Any(p => p.Name == unique); n++) { string end = " " + n; unique = (name.Length + end.Length > MaxName ? name[..(MaxName - end.Length)].TrimEnd() : name) + end; }
        All.Add(new Profile { Name = unique, Data = data });
        Active = All.Count - 1;
        live.CopyFrom(data);
        return null;
    }

    public void Save(Settings live)
    {
        Keep(live);
        if (_path is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            // Først en ny fil, så byttes der. Slukker pc'en midt i det, er den gamle der stadig.
            string temp = _path + ".new";
            File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, _path, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Profilerne huskes så bare ikke til næste gang.
        }
    }
}
