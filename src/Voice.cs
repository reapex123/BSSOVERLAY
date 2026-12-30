using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace BssOverlay;

/// <summary>
/// Afspiller de indbyggede stemmeklip (Google Oversæt-stemmen; dem til blå og hvid hive er Windows' egen). Der bruges ikke internet. Klippene ligger i hukommelsen og afspilles
/// på den højttaler, Windows bruger lige nu, så det virker også, når man skifter headset, mens BSS Boost Overlay er åben.
/// </summary>
public sealed class Speaker(Settings settings)
{
    public const string Precision = "precision", Star = "scorch", StarEnding = "scorch_end", StarIncoming = "scorch_incoming", CoconutIncoming = "coconut_incoming",
        PopStar = "pop", PopEnding = "pop_end", PopIncoming = "pop_incoming", Bombs = "bombs", Drain = "drain", AuraFull = "aura",
        GummyStar = "gummy", GummyEnding = "gummy_end", GummyIncoming = "gummy_incoming";
    /// <summary>De tre beskeder om hivens egen stjerne: den starter, den er ved at slutte, og den er lige ved at komme.</summary>
    public static (string Begins, string Ends, string Comes) StarOf(string hive) => hive == Catalog.Blue ? (PopStar, PopEnding, PopIncoming) : hive == Catalog.White ? (GummyStar, GummyEnding, GummyIncoming) : (Star, StarEnding, StarIncoming);
    public static readonly string[] All = [Precision, Star, StarEnding, StarIncoming, CoconutIncoming, PopStar, PopEnding, PopIncoming, Bombs, Drain, AuraFull, GummyStar, GummyEnding, GummyIncoming];

    private readonly BlockingCollection<(string Clip, long At)> _line = [];
    private Thread? _thread;
    private volatile bool _failed;

    /// <summary>Kunne Windows ikke afspille det sidste klip?</summary>
    public bool Failed => _failed;

    /// <summary>Det, der er blevet sagt. Bruges af testene, hvor højttaleren er slået fra.</summary>
    internal List<string> Said { get; } = [];

    public void Say(string clip)
    {
        Said.Add(clip);
        if (Said.Count > 200) Said.RemoveRange(0, 100);
        if (Settings.TestMode) return;
        if (_thread is null) { _thread = new Thread(Loop) { IsBackground = true, Name = "Voice" }; _thread.Start(); }
        _line.Add((clip, Environment.TickCount64));
    }

    // Beskederne siges én ad gangen i rækkefølge. En, der har ventet for længe, passer ikke mere.
    private void Loop()
    {
        foreach (var (clip, at) in _line.GetConsumingEnumerable())
            if (Environment.TickCount64 - at < 4000) _failed = !Play(clip, settings.VoiceVolume);
    }

    /// <summary>Et almindeligt lydklip (WAV) med lydstyrken regnet ind.</summary>
    internal static byte[] Sound(string clip, double volume)
    {
        using var from = Catalog.IconStream("say_" + clip); var wav = new byte[from.Length]; from.ReadExactly(wav);
        var samples = MemoryMarshal.Cast<byte, short>(wav.AsSpan(44)); double k = Math.Clamp(volume / 100, 0, 1);
        for (int i = 0; i < samples.Length; i++) samples[i] = (short)(samples[i] * k);
        return wav;
    }

    /// <summary>Venter, til klippet er færdigt. Falsk, hvis Windows ikke kunne afspille det.</summary>
    internal static bool Play(string clip, double volume) => PlaySound(Sound(clip, volume), IntPtr.Zero, 0x0004 | 0x0002); // fra hukommelsen, og intet bip ved fejl

    [DllImport("winmm.dll", SetLastError = true)] private static extern bool PlaySound(byte[] sound, IntPtr module, int flags);
}

/// <summary>Bestemmer, hvornår der skal siges noget. Hver besked kommer én gang pr. nedtælling.</summary>
public sealed class Announcer(Settings settings, Action<string> speak)
{
    private readonly EndAlarm _precisionEnd = new(), _starEnd = new();
    private bool _starOn;
    private double _starSeen = double.NegativeInfinity;
    private readonly CountAlarm _scorch = new(), _coconut = new(), _bombs = new(), _drain = new(), _aura = new();
    /// <summary>Så meget før den fulde tæller siges der til.</summary>
    private const int Before = 5;
    private double _auraAt = double.NegativeInfinity;
    /// <summary>Så længe Precision er ved at løbe ud, siges det igen med dette mellemrum.</summary>
    public const double RepeatEvery = 3;
    private double _repeatAt = double.PositiveInfinity;

    private void say(string clip) { if (settings.Voice) speak(clip); }

    public void Update(Snapshot snap, double now)
    {
        var p = snap[Catalog.Precision];
        if (_precisionEnd.Reached(p, settings.VoiceSeconds, now)) { if (settings.VoicePrecision) say(Speaker.Precision); _repeatAt = now + RepeatEvery; }
        // Fornyes den, eller er den væk, er der ikke mere at sige. Et ikon, der blinker et øjeblik, er ikke væk.
        else if (_precisionEnd.Gone(now) || (p.Active && p.Timed && p.Seconds > settings.VoiceSeconds + 0.5)) _repeatAt = double.PositiveInfinity;
        else if (p.Active && now >= _repeatAt) { _repeatAt = now + RepeatEvery; if (settings.VoicePrecision && settings.VoicePrecisionRepeat) say(Speaker.Precision); }

        if (_coconut.Reached(snap.Counters.GetValueOrDefault("coconut"), settings.VoiceCoconutAt, true, now) && settings.VoiceCoconut) say(Speaker.CoconutIncoming);
        var def = Catalog.StarOf(settings.Hive); var (begins, ends, comes) = Speaker.StarOf(settings.Hive);
        var star = snap[def];
        if (star.Active)
        {
            // Kun når vi har set den begynde. Var den der allerede, da programmet åbnede, er den ikke lige startet.
            if (!_starOn && now - _starSeen > 3 && star.Timed && star.Seconds > def.Duration - 5 && settings.VoiceStar) say(begins);
            _starSeen = now;
        }
        _starOn = star.Active;
        if (_starEnd.Reached(star, settings.VoiceSeconds, now) && settings.VoiceStarEnding) say(ends);
        // Tælleren er tæt på de 30, der starter Scorching Star og Pop Star. Gummy Star har intet tal: den er på vej, når cirklen lyser igen efter pausen.
        int? count = snap.Counters.GetValueOrDefault(Catalog.StarCount(settings.Hive)); if (settings.White && star.Active) count = 0; // så den kan siges igen næste gang
        if (_scorch.Reached(count, settings.IncomingAt, !star.Active, now) && settings.VoiceIncoming) say(comes);
        if (!settings.Blue) return;
        if (_bombs.Reached(snap.Counters.GetValueOrDefault("bubblebombs"), 25 - Before, true, now) && settings.VoiceBombs) say(Speaker.Bombs);
        if (_drain.Reached(snap.Counters.GetValueOrDefault("drain"), 30 - Before, true, now) && settings.VoiceDrain) say(Speaker.Drain);
        // Ikonet kan blinke, når man går ud og ind af en ballon. Så siges det ikke igen med det samme.
        var aura = snap[Catalog.Aura];
        if (_aura.Reached(aura.Active ? aura.Stacks : 0, Catalog.Aura.MaxStacks, true, now) && now - _auraAt > 15) { _auraAt = now; if (settings.VoiceAura) say(Speaker.AuraFull); }
    }

}

/// <summary>
/// Siger til én gang, når en nedtælling når grænsen. Der huskes, hvornår buffen slutter, og ikke om den var der lige før.
/// Så koster det ikke en besked, at ikonet blinker, og den samme nedtælling giver aldrig to.
/// </summary>
public sealed class EndAlarm
{
    private double _told = double.NegativeInfinity, _since = double.NaN, _last = double.NegativeInfinity;

    public bool Gone(double now) => now - _last > 1.5;

    public bool Reached(BuffState s, double limit, double now)
    {
        if (!s.Active || !s.Timed) { if (Gone(now)) _since = double.NaN; return false; }
        if (double.IsNaN(_since)) _since = now;
        _last = now;
        double end = now + s.Seconds;
        // Uret kan blive rettet lidt til undervejs. Slutter buffen mere end 4 sekunder senere, er den fornyet.
        if (s.Seconds > limit || now - _since < 0.4 || end - _told < 4) return false;
        _told = end;
        return true;
    }
}

/// <summary>Siger til én gang, når en tæller når et tal. Tallet skal holde et øjeblik, så en enkelt fejllæsning ikke tæller, og først når det har været nede igen, er den klar på ny.</summary>
public sealed class CountAlarm
{
    private bool _ready = true;
    private double _highSince = double.NaN, _lowSince = double.NaN;
    private int? _before;

    public bool Reached(int? count, int at, bool allowed, double now)
    {
        bool high = count >= at && allowed, low = count < at - 5;
        _highSince = !high ? double.NaN : double.IsNaN(_highSince) ? now : _highSince;
        _lowSince = !low ? double.NaN : double.IsNaN(_lowSince) ? now : _lowSince;
        if (now - _lowSince > 0.6) _ready = true;
        if (count < at) _before = count;
        // Under et boost går det hurtigt. Var tallet lige under grænsen før, er der ingen grund til at vente og se.
        double wait = _before > at - 8 ? 0.08 : 0.4;
        if (!_ready || !(now - _highSince > wait)) return false;
        _ready = false;
        return true;
    }
}
