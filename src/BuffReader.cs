using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using D = System.Drawing;

namespace BssOverlay;

/// <param name="Timed">Falsk, når tiden ikke kendes, og der kun kan vises stacks.</param>
public sealed record BuffState(bool Active, int? Stacks, double Seconds, double Fraction, bool Timed = true)
{
    public static readonly BuffState Off = new(false, null, 0, 0);
}

public sealed record Snapshot(IReadOnlyDictionary<string, BuffState> Buffs, IReadOnlyDictionary<string, int?> Counters)
{
    public BuffState this[BuffDef b] => Buffs.TryGetValue(b.Id, out var s) ? s : BuffState.Off;
}

/// <summary>
/// Følger én buff over tid. Uret går hele tiden, også når ikonet er uklart et øjeblik; aflæsningerne retter det kun til.
/// </summary>
public sealed class BuffTracker(BuffDef def)
{
    private readonly double _pixel = def.Duration / BuffTemplate.Size; // sekunder pr. pixel af ikonets højde
    // Buffen løber ud et sted mellem _early og _late. Hver aflæsning gør intervallet smallere.
    private double _early, _late, _lastSeen = double.NegativeInfinity;
    private double _heldFill, _heldSince, _readAt;
    private int _seen, _jumps, _x, _empty;
    private double _end = double.NegativeInfinity; // kun ikoner uden synlig tid
    private int? _stacks, _candidate;
    private double _level, _nextLevel = -1; // kun målere: hvor meget af ikonet der er fyldt

    /// <summary>En velkendt buff må være væk lidt længere (ikonet hopper), før flisen slukkes.
    /// Har den tid tilbage, forsvinder den ikke af sig selv i spillet, så dér er der endnu mere tålmodighed.</summary>
    /// De sidste par pixels kan ikke ses. Er det dem, der er tilbage, bliver flisen stående, til uret er løbet ud.
    private double Patience => def.Linger == 0 && !def.Sticker && def.Duration > 0 && _seen >= 6 && (_early + _late) / 2 - _lastSeen is var rest && rest > 0 && rest <= 3.2 * _pixel ? Math.Clamp(rest, 0.7, 4) : def.Linger > 0 && _seen >= 4 ? def.Linger : def.Sticker && _seen >= 6 ? (_end - _lastSeen is > 0 and < 2 ? 0.7 : 2.5) : _seen >= 12 && def.Duration > 0 && (_early + _late) / 2 - _lastSeen > 1.5 ? 1.6 : _seen >= 6 ? 0.7 : 0.35;
    private bool Running(double now) => _seen >= 2 && now - _lastSeen <= Patience;

    /// <param name="prompt">Her dækker spillets egen "E"-boks rækken.</param>
    public void Update(BuffReading? r, double now, (int Left, int Right)? prompt = null)
    {
        bool running = Running(now);
        if (r is not null) _readAt = now;
        else if (running && prompt is { } box && _x > box.Left - BuffTemplate.Size && _x < box.Right && now - _readAt < (def.Duration > 0 ? def.Duration : 6)) { Hold(now); return; }
        // Et næsten tomt ikon tæller kun, hvis buffen allerede kørte og sidder samme sted.
        if (r is null || (r.NearlyEmpty && def.Most == 0 && !(running && Math.Abs(r.X - _x) <= 80)))
        {
            if (!running && now - _lastSeen > Patience) { _seen = 0; _empty++; }
            return;
        }
        if (now - _lastSeen > Patience) { _seen = 0; _stacks = null; _candidate = null; _jumps = 0; _heldSince = now; }

        if (def.Sticker)
        {
            // Tiden kendes kun, hvis rækken var synlig uden ikonet lige før. Dukker det op igen midt i forløbet, er det den samme.
            if (_seen == 0 && now > _end) _end = _empty >= 5 ? now + def.Duration : double.NegativeInfinity;
            _empty = 0;
        }
        else if (def.Duration > 0)
        {
            // Et rigtigt ikon tømmes. Står det stille midtvejs meget længere, end det kan, er det ikke en buff.
            if (Math.Abs(r.High - _heldFill) > 0.001 || r.Low > 0.95) { _heldFill = r.High; _heldSince = now; }
            else if (now - _heldSince > (r.High - r.Low) * def.Duration + 3 * _pixel + 0.6) { _seen = 0; return; }

            double slack = _pixel * 0.6;
            double early = now + r.Low * def.Duration - slack, late = now + r.High * def.Duration + slack;
            // Et ikon hopper kun, når buffen fornyes. Det kan aldrig give mindre tid, så et lavere tal er en fejlmåling.
            if (_seen >= 2 && r.Popping && late < _early) { }
            else if (_seen == 0) (_early, _late) = (early, late);
            else if (early > _late + slack * 0.5 + 0.05 || late < _early - slack * 0.5 - 0.05)
            {
                // Helt ny buff, og de to første aflæsninger er uenige: ikonet er ved at hoppe frem. Vent på to, der passer sammen.
                if (_seen < 2) { (_early, _late) = (early, late); _seen = 0; _jumps = -1; }
                // Buffen er fornyet. Hopper ikonet samtidig, er vi sikre med det samme; ellers kræves to aflæsninger.
                if (++_jumps >= 2 || (_seen > 0 && r.Popping && early > _late)) { (_early, _late) = (early, late); _jumps = 0; }
            }
            else
            {
                _jumps = 0;
                _early = Math.Max(_early, early); _late = Math.Min(_late, late);
                if (_early > _late) { double mid = (_early + _late) / 2; (_early, _late) = (mid, mid); }
            }
        }

        // Et nyt tal skal ses to gange. Kan tallet ikke læses, beholdes det gamle.
        if (r.Stacks is { } s)
        {
            if (_stacks is null || s == _candidate) _stacks = s;
            _candidate = s;
        }
        // En ny højde skal også ses to gange, for ikonet hopper, hver gang der kommer mere på.
        if (def.Most > 0) { if (_seen == 0 || Math.Abs(r.Fill - _nextLevel) < 0.03) _level = r.Fill; _nextLevel = r.Fill; }
        _x = r.X;
        _seen++;
        _lastSeen = now;
    }

    /// <summary>Buff-rækken kan ikke ses lige nu (et vindue dækker). Uret går videre, og flisen bliver stående.</summary>
    public void Hold(double now)
    {
        if (Running(now)) { _lastSeen = now; _heldSince = now; }
        else _empty = 0;
    }

    /// <summary>Så mange sekunder kan uret være forkert til hver side.</summary>
    public double Doubt => (_late - _early) / 2;
    /// <summary>Passer det med aflæsningerne, at buffen slutter her?</summary>
    public bool Fits(double end) => end > _early - 1.5 * _pixel && end < _late + 1.5 * _pixel;

    public BuffState State(double now)
    {
        if (_seen < 2) return BuffState.Off;
        if (def.Duration <= 0) return Running(now) ? new BuffState(true, _stacks, 0, def.Most > 0 ? _level : 1, false) : BuffState.Off;
        if (def.Sticker)
        {
            if (!Running(now)) return BuffState.Off;
            double rest = _end - now;
            return rest > 0 ? new BuffState(true, _stacks, rest, rest / def.Duration) : new BuffState(true, _stacks, 0, 1, false);
        }
        double left = Math.Min((_early + _late) / 2 - now, def.Duration);
        // De sidste par pixels kan ikke ses, så dér tælles der færdig på uret.
        bool finishing = (_early + _late) / 2 - _lastSeen < 2.2 * _pixel;
        if (left <= 0 || (!Running(now) && !finishing)) return BuffState.Off;
        return new BuffState(true, _stacks, left, left / def.Duration);
    }
}
/// <summary>Læser skærmen ca. 15 gange i sekundet på en baggrundstråd.</summary>
public sealed class BuffReader : IDisposable
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly object _lock = new();
    private readonly Dictionary<string, BuffTracker> _trackers = Catalog.Buffs.ToDictionary(b => b.Id, b => new BuffTracker(b));
    private readonly BuffBar _bar = new();
    private readonly CounterRow _counterRow = new();
    private readonly ManualResetEventSlim _stop = new();
    private readonly Thread _thread, _fast, _side;
    private readonly Dictionary<string, CountMemory> _counters = [];
    private D.Rectangle[] _own = [];
    private volatile bool _robloxFound, _covering, _hidden, _hiddenByMe;

    public BuffReader()
    {
        _thread = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "BuffReader" };
        _thread.Start();
        _fast = new Thread(CounterLoop) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Counters" };
        _fast.Start();
        _side = new Thread(LootLoop) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Messages" };
        _side.Start();
    }

    public bool RobloxFound => _robloxFound;

    /// <summary>Den slags hive, der ledes efter buffs til.</summary>
    public string Hive { get => _hive; set => _hive = value; }
    private volatile string _hive = Catalog.Red;

    /// <summary>Overlayets egne fliser ligger oven på buff-rækken, så den kan ikke læses.</summary>
    public bool Covering => _covering;

    /// <summary>Et andet vindue ligger oven på buff-rækken. Så holdes tallene i gang på uret, til rækken kan ses igen.</summary>
    public bool Hidden => _hidden;
    public bool HiddenByMe => _hiddenByMe;

    /// <summary>Overlayets egne vinduer i skærm-pixels. De bliver aldrig læst som buffs.</summary>
    public void SetOwnWindows(D.Rectangle[] areas) { lock (_lock) _own = areas; }

    /// <summary>Boostet, der måles på. Tallene læses kun, mens det kører.</summary>
    public BoostMeter Meter { get; } = new();
    /// <summary>Boost-siden er åben, så HPS og PPS skal vises, også uden et boost.</summary>
    public bool WatchRates { get => _watchRates; set => _watchRates = value; }
    private volatile bool _watchRates;

    /// <summary>Udsnittet, som luppen viser.</summary>
    public ZoomSpec Zoom { get => _zoom; set => _zoom = value; }
    private volatile ZoomSpec _zoom = ZoomSpec.PerSecond;
    private volatile ZoomPicture? _honey, _pollen, _starSaw, _coconut, _pop, _gummy;
    public ZoomPicture? StarSaw => _starSaw;
    /// <summary>Pop Star-tælleren. I blå hive tager den Star Saws plads.</summary>
    public ZoomPicture? Pop => _pop;
    /// <summary>Gummy Star-tælleren. Kun i hvid hive, hvor den står ved siden af Star Saw.</summary>
    public ZoomPicture? Gummy => _gummy;
    private readonly SawTimer _saw = new();
    private double _sawEnd = double.NegativeInfinity;
    /// <summary>Hvornår saven er væk, på samme ur som Now.</summary>
    public double SawEnd => Volatile.Read(ref _sawEnd);
    public ZoomPicture? Coconut => _coconut;
    public ZoomPicture? Honey { get => _honey; private set => _honey = value; }
    public ZoomPicture? Pollen { get => _pollen; private set => _pollen = value; }
    /// <summary>Skal der ledes efter en Smiley på fieldet? Kun når nogen har brug for svaret, for det er hele skærmen, der ses igennem.</summary>
    public bool WatchField { get => _watchField; set => _watchField = value; }
    private volatile bool _watchField;
    private double _smileySeen = double.NegativeInfinity, _smileyUntil = double.NegativeInfinity;
    private int _smileyHits;
    /// <summary>Skiven drejer rundt og kan ikke ses, når den står på kant. Er den set flere gange, ventes der derfor lidt, før den regnes for væk.</summary>
    public bool SmileyOnField => Now < Volatile.Read(ref _smileyUntil);
    private void SawSmiley()
    {
        double now = Now; _smileyHits = now - _smileySeen < 3 ? _smileyHits + 1 : 1; _smileySeen = now;
        Volatile.Write(ref _smileyUntil, now + (_smileyHits >= 2 ? 1.5 : 1));
    }
    /// <summary>Ikoner, der har været i rækken for nylig, det nyeste først. Bruges, når brugeren skal pege på et.</summary>
    public RecentIcons.Seen[] Recent => _recentList;
    private readonly RecentIcons _recent = new();
    private volatile RecentIcons.Seen[] _recentList = [];
    private double _recentAt;
    private readonly IconTimer _stingerTimer = new("stinger", 30);
    private readonly FieldBoosts _boosts = new();
    private volatile IconNow[] _allBoosts = [];
    /// <summary>Alle field boosts, der er i gang lige nu.</summary>
    public IconNow[] AllBoosts => _allBoosts;
    /// <summary>De fields, brugeren vil følge. Tom er alle.</summary>
    public string[] BoostFields { get => _boostFields; set => _boostFields = value; }
    private volatile string[] _boostFields = [];
    private volatile RowIcon[] _stingerIcons = [], _boostIcons = [];
    private readonly RowFinder _stingerFinder = new();
    private volatile IconNow? _stinger, _fieldBoost, _smoothie, _purple;
    // De to drikke. De kan ikke være i gang på samme tid, for en Super Smoothie afløser en Purple Potion.
    private readonly IconTimer _smoothieTimer = new("smoothie", 1200), _purpleTimer = new("purple", 900);
    private readonly RowFinder _smoothieFinder = new(turn: 1), _purpleFinder = new(turn: 2);
    private readonly RowIcon[] _smoothieIcons = RowIcons.All(RowIcons.Smoothie), _purpleIcons = RowIcons.All(RowIcons.Purple);
    private volatile bool _watchDrinks = true;
    public IconNow? Smoothie => _smoothie;
    public IconNow? Purple => _purple;
    public bool WatchDrinks { get => _watchDrinks; set => _watchDrinks = value; }
    private volatile bool _watchIcons = true;
    public IconNow? Stinger => _stinger;
    public IconNow? FieldBoost => _fieldBoost;
    public bool WatchIcons { get => _watchIcons; set => _watchIcons = value; }
    /// <summary>Så mange har brugeren selv peget på.</summary>
    public int PickedStingers { get; private set; }
    public int PickedBoosts { get; private set; }
    /// <summary>Henter de indbyggede ikoner og dem, brugeren har peget på.</summary>
    public void LoadIcons() { _stingerIcons = RowIcons.All(RowIcons.Stinger); _boostIcons = RowIcons.All(RowIcons.Boost); PickedStingers = RowIcons.Load(RowIcons.Stinger).Length; PickedBoosts = RowIcons.Load(RowIcons.Boost).Length; _stinger = null; _fieldBoost = null; _allBoosts = []; }

    private sealed record Spots(IntPtr Window, bool Blue, D.Rectangle? First, D.Rectangle? Coconut, D.Rectangle? Gummy, int Width, int Height, D.Rectangle[] Ignore);
    private volatile Spots? _spots;
    /// <summary>Kaldes på læserens tråd, hver gang der er nye billeder af de to cirkler.</summary>
    public event Action? CountersRead;

    /// <summary>De to cirkler har deres egen hurtige runde: kun det lille stykke skærm, de fylder, og uden at vente på noget andet.</summary>
    private void CounterLoop()
    {
        ScreenGrab.Named("cirkler"); using var grab = new ScreenGrab.Grabber();
        while (!_stop.Wait(_watchCounters && _spots is not null ? 20 : 200))
        {
            if (!_watchCounters || _spots is not { } s || ScreenGrab.ClientArea(s.Window) is not { } a) continue;
            var place = CounterRow.Band(a.Width, a.Height);
            if (place.Width != s.Width || place.Height != s.Height) continue; // vinduet har fået ny størrelse; vent på den store runde
            var bandNow = place; bandNow.Offset(a.X, a.Y); bool see = ScreenGrab.SeesThrough(s.Window, bandNow);
            D.Rectangle? star = Ready(s.First), coco = Ready(s.Coconut), gummy = Ready(s.Gummy);
            if ((star ?? coco ?? gummy) is not { } first) continue;
            var both = D.Rectangle.Union(D.Rectangle.Union(first, coco ?? first), gummy ?? first);
            try
            {
                var screen = both; screen.Offset(a.X + place.X, a.Y + place.Y);
                if ((see ? grab.FromWindow(screen) : grab.Take(screen)) is not { } img) continue;
                double now = Now;
                if (star is { } p) { p.Offset(-both.X, -both.Y); var pic = img.Cut(p, now); if (s.Blue) _pop = pic; else { _starSaw = pic; _saw.Update(SawTimer.Number(pic), now); Volatile.Write(ref _sawEnd, _saw.End); } }
                if (coco is { } q) { q.Offset(-both.X, -both.Y); _coconut = img.Cut(q, now); }
                if (gummy is { } u) { u.Offset(-both.X, -both.Y); _gummy = img.Cut(u, now); }
                CountersRead?.Invoke();
            }
            catch (Win32Exception) { _stop.Wait(900); }

            D.Rectangle? Ready(D.Rectangle? spot)
            {
                if (spot is not { } part) return null;
                part.Intersect(new D.Rectangle(0, 0, s.Width, s.Height));
                if (part.Width != CounterRow.LensWidth || part.Height != CounterRow.LensHeight) return null;
                if (see) return part;
                var inGame = part; inGame.Offset(place.X, place.Y);
                // En ramme, der kun lige rører kanten, dækker ikke noget.
                inGame.Inflate(-7, -7);
                if (s.Ignore.Any(r => r.IntersectsWith(inGame))) return null;
                inGame.Offset(a.X, a.Y);
                return ScreenGrab.IsCovered(s.Window, inGame) ? null : part;
            }
        }
    }

    /// <summary>Vises en af de runde tællere stort?</summary>
    public bool WatchCounters { get => _watchCounters; set => _watchCounters = value; }
    private volatile bool _watchCounters = true;
    public double Now => _clock.Elapsed.TotalSeconds;
    /// <summary>Er X-Flame-cirklen lige blevet bleg? Sandt, når den ikke er set i et kvart sekund, mens en af de andre stadig kan ses. Så er den ikke bare dækket.</summary>
    public bool XFlameGone { get { double now = Now; lock (_lock) return _counters.TryGetValue("xflame", out var x) && now - x.Seen > 0.25 && _counters.Any(c => c.Key != "xflame" && now - c.Value.Seen < 0.2); } }

    public Snapshot Current()
    {
        double now = _clock.Elapsed.TotalSeconds; string hive = _hive;
        // Lige efter et skift er der stadig tal fra den anden hive. De hører ikke til her.
        lock (_lock)
            return new Snapshot(Catalog.BuffsFor(hive).ToDictionary(b => b.Id, b => _trackers[b.Id].State(now)),
                _counters.Where(c => now - c.Value.Seen < 1.5 && Catalog.Shown(c.Key, hive)).ToDictionary(c => c.Key, c => c.Value.Value));
    }

    private void Loop()
    {
        ScreenGrab.Named("buffs"); IntPtr window = IntPtr.Zero;
        using ScreenGrab.Grabber grabTop = new(), grabAll = new(), grabBand = new();
        for (int round = 0; !_stop.Wait(_hidden ? 250 : 50); round++)
        {
            if (_bar.Hive != _hive) { _bar.Hive = _hive; _counterRow.Hive = _hive; }
            var area = ScreenGrab.ClientArea(window);
            if (area is null)
            {
                window = ScreenGrab.FindRoblox();
                area = ScreenGrab.ClientArea(window);
            }
            _robloxFound = area is not null;
            if (area is not { } a) { _stop.Wait(900); continue; }

            try
            {
                D.Rectangle[] own;
                lock (_lock) own = _own;
                var mineAt = own.Select(r => { r.Offset(-a.X, -a.Y); return r; }).ToArray();
                // Ligger der noget oven på rækken eller tallene, læses Roblox-vinduet alene. Så er intet dækket.
                var topAt = new D.Rectangle(a.X, a.Y, a.Width, Math.Min(BuffBar.BandHeight, a.Height));
                var alone = ScreenGrab.SeesThrough(window, topAt) ? grabTop.FromWindow(topAt) : null; bool see = alone is not null; var ignore = see ? [] : mineAt;
                _covering = ignore.Any(r => r.IntersectsWith(new D.Rectangle(0, 45, Math.Min(1200, a.Width), 60)));

                var cover = see ? IntPtr.Zero : ScreenGrab.TopCover(window, a);
                _hiddenByMe = cover != IntPtr.Zero && ScreenGrab.IsOurs(cover);

                {
                    var top = alone ?? grabTop.Take(topAt);
                    double now = _clock.Elapsed.TotalSeconds;
                    var found = _bar.Read(top, ignore);
                    var prompt = KeyPrompt.Find(top);
                    Honey = Zoomed(true) ?? Honey; Pollen = Zoomed(false) ?? Pollen;
                    if ((Meter.Running || _watchRates) && (!Settings.TestMode || ScreenGrab.LiveTest || ScreenGrab.Playback is not null))
                    {
                        var part = HoneyReader.Area(top.Width); var onScreen = part; onScreen.Offset(a.X, a.Y);
                        if (!ignore.Any(r => r.IntersectsWith(part)) && (see || !ScreenGrab.IsCovered(window, onScreen))) Meter.Feed(HoneyReader.Read(top), now);
                    }
                    ZoomPicture? Zoomed(bool honey)
                    {
                        var part = Zoom.Area(honey, top.Width, top.Height);
                        // Lå luppen oven på feltet, ville den vise sig selv.
                        if (ignore.Any(r => r.IntersectsWith(part))) return null;
                        var onScreen = part; onScreen.Offset(a.X, a.Y);
                        return !see && ScreenGrab.IsCovered(window, onScreen) ? null : top.Cut(part, now);
                    }
                    if (cover == IntPtr.Zero && _bar.Row is { } line && now - _recentAt > 0.4)
                    {
                        _recentAt = now; _recent.Look(top, line, now, found.Values, ignore); _recentList = _recent.List;
                    }
                    _stinger = Follow(_stingerFinder, _stingerTimer, _stingerIcons);
                    _smoothie = _watchDrinks ? Follow(_smoothieFinder, _smoothieTimer, _smoothieIcons) : null;
                    _purple = _watchDrinks ? Follow(_purpleFinder, _purpleTimer, _purpleIcons) : null; 
                    _allBoosts = _watchIcons && _boostIcons.Length > 0 && _bar.Row is { } line0 ? _boosts.Update(top, line0, _boostIcons, now, prompt, center => ignore.Any(r => r.IntersectsWith(new D.Rectangle(center - 19, line0, RowIcon.Size, RowIcon.Size))), cover != IntPtr.Zero) : [];
                    _fieldBoost = _boosts.Pick(_allBoosts, _boostFields);
                    IconNow? Follow(RowFinder finder, IconTimer timer, RowIcon[] icons)
                    {
                        if (!_watchIcons || icons.Length == 0 || _bar.Row is not { } y) return null;
                        var hit = finder.Find(top, y, icons);
                        bool mine = hit is { } h && ignore.Any(r => r.IntersectsWith(new D.Rectangle(h.Center - 19, y, RowIcon.Size, RowIcon.Size)));
                        return timer.Update(mine ? null : hit, top, y, now, prompt, mine || (cover != IntPtr.Zero && hit is null));
                    }
                    _hidden = cover != IntPtr.Zero && found.Count == 0;
                    lock (_lock)
                        foreach (var (id, tracker) in _trackers)
                        {
                            if (cover != IntPtr.Zero && !found.ContainsKey(id)) tracker.Hold(now);
                            else tracker.Update(found.GetValueOrDefault(id), now, prompt);
                        }
                }

                if (_watchField && round % 5 == 1)
                {
                    var (score, where) = FieldSmiley.Find(grabAll.Take(a), mineAt);
                    // Er det et andet vindue, der ligger oven på spillet, tæller det ikke.
                    if (score >= FieldSmiley.Need && !ScreenGrab.IsCovered(window, new D.Rectangle(a.X + where.X - 8, a.Y + where.Y - 8, 16, 16))) SawSmiley();
                }

                if (round % 2 == 0) // tallene skifter hurtigt under et boost
                {
                    var place = CounterRow.Band(a.Width, a.Height);
                    var band = place; band.Offset(a.X, a.Y);
                    var row = (ScreenGrab.SeesThrough(window, band) ? grabBand.FromWindow(band) : null) ?? grabBand.Take(band); double now = _clock.Elapsed.TotalSeconds;
                    // Her læses tallene, og cirklerne findes. Selve billederne af cirklerne tager CounterLoop, som ikke skal vente på buff-rækken.
                    var values = _counterRow.Read(row);
                    _spots = new Spots(window, _counterRow.Hive == Catalog.Blue, _counterRow.Area(_counterRow.Hive == Catalog.Blue ? "pop" : "starsaw"), _counterRow.Area("coconut"), _counterRow.Hive == Catalog.White ? _counterRow.Area("gummy") : null, row.Width, row.Height, mineAt);
                    lock (_lock)
                        foreach (var (id, value) in values)
                        {
                            if (!_counters.TryGetValue(id, out var memory)) _counters[id] = memory = new CountMemory();
                            memory.Update(value, now);
                        }
                }
            }
            catch (Win32Exception)
            {
                // Skærmen kan ikke læses lige nu (fx låst pc). Prøv igen om lidt.
                _stop.Wait(900);
            }
        }
    }

    /// <summary>Al den wax, der er talt.</summary>
    public LootLog Loot { get; } = new();
    public bool WatchLoot { get => _watchLoot; set => _watchLoot = value; }
    /// <summary>Alle andre ting, der er talt, til Macro-siden.</summary>
    public LootLog Resources { get; } = new(everything: true);
    public bool WatchMacro { get => _watchMacro; set => _watchMacro = value; }
    /// <summary>Timerne for dispensere. De startes af beskeder som "+5 Tickets (from Wealth Clock)".</summary>
    public TimerBoard Timers { get; } = new();
    public bool WatchTimers { get => _watchTimers; set => _watchTimers = value; }
    private volatile bool _watchTimers;
    private volatile bool _watchLoot, _watchMacro, _mineOnTop;
    /// <summary>Et af BSS Boost Overlays egne vinduer ligger hen over beskederne.</summary>
    public bool MineOnMessages => _mineOnTop;
    public enum LootState { Off, NoGame, Covered, NoText, Reading }
    /// <summary>Kan beskederne læses lige nu?</summary>
    public LootState Messages => (LootState)_messages;
    private volatile int _messages;

    /// <summary>Beskederne i højre side har deres egen runde, så de aldrig venter på noget andet. En besked står der i syv sekunder, og der kigges ti gange i sekundet.</summary>
    private void LootLoop()
    {
        ScreenGrab.Named("beskeder"); using var grab = new ScreenGrab.Grabber(); MessageTracker? tracker = null; PromptWatch? watch = null; PromptBox? prompt = null; ScreenGrab.Grabber? keep = null; IntPtr window = IntPtr.Zero; double last = double.NegativeInfinity;
        LootState state = LootState.Off;
        while (!_stop.Wait(state == LootState.Reading ? 100 : state is LootState.Off or LootState.Covered ? 250 : 1000))
        {
            _messages = (int)(state = Look());
        }
        Loot.Flush(); Resources.Flush(); keep?.Dispose();

        LootState Look()
        {
            if ((!_watchLoot && !_watchMacro && !_watchTimers) || (Settings.TestMode && !ScreenGrab.LiveTest && ScreenGrab.Playback is null)) return LootState.Off;
            if (ScreenGrab.ClientArea(window) is not { } a && (ScreenGrab.ClientArea(window = ScreenGrab.FindRoblox()) is not { } b || (a = b).IsEmpty)) return LootState.NoGame;
            var area = MessageBars.Area(a.Width, a.Height); area.Offset(a.X, a.Y);
            // Ligger der et vindue hen over det nederste af siden, hvor alle beskeder begynder, kan der ikke læses noget.
            bool see = ScreenGrab.SeesThrough(window, area);
            if (!see && ScreenGrab.IsCovered(window, new D.Rectangle(area.Right - 350, area.Bottom - 150, 330, 20)) && ScreenGrab.IsCovered(window, new D.Rectangle(area.Right - 350, area.Bottom - 280, 330, 20))) return LootState.Covered;
            tracker ??= new MessageTracker { Heard = text => { if (_watchTimers) Timers.Hear(text); } }; if (!tracker.Works) return LootState.NoText;
            try
            {
                D.Rectangle[] own; lock (_lock) own = _own;
                double now = Now;
                if (_watchTimers)
                {
                    // Boksen øverst, når man står ved en dispenser. Den læses kun, når den er der, og kun når spillet er forrest.
                    var box = PromptBox.Area(a.Width); box.Offset(a.X, a.Y);
                    watch ??= new PromptWatch(Timers); prompt ??= new PromptBox(); keep ??= new ScreenGrab.Grabber();
                    bool through = ScreenGrab.SeesThrough(window, box), free = !own.Any(o => o.IntersectsWith(box)) && !ScreenGrab.IsCovered(window, box);
                    var boxed = through ? keep.FromWindow(box) : free ? keep.Take(box) : null;
                    watch.Update(boxed is null ? null : prompt.Look(boxed, now), () => PromptBox.Taken(box) && ScreenGrab.Foreground() == window, now);
                } var alone = see ? grab.FromWindow(area) : null; see = alone is not null; var img = alone ?? grab.Take(area);
                // De ti nederste beskeder.
                var bars = new D.Rectangle(area.Right - 355, area.Bottom - 390, 339, 350); _mineOnTop = !see && own.Any(o => { var i = D.Rectangle.Intersect(o, bars); return i.Width > 8 && i.Height > 4; });
                bool wax = _watchLoot, macro = _watchMacro;
                foreach (var gain in tracker.Update(img, now, Blocked)) { if (wax) Loot.Add(gain); if (macro) Resources.Add(gain); }
                if (now - last < 1) { if (wax) Loot.Watch(now - last); if (macro) Resources.Watch(now - last); }
                last = now; return LootState.Reading;

                bool Blocked(Bar bar)
                {
                    if (see) return false;
                    var r = new D.Rectangle(area.X + bar.Left, area.Y + bar.Top, bar.Right - bar.Left, bar.Height);
                    return own.Any(o => o.IntersectsWith(r)) || ScreenGrab.IsCovered(window, r);
                }
            }
            catch (Exception e) when (e is Win32Exception or System.Runtime.InteropServices.COMException) { return LootState.NoGame; } // skærmen er låst; prøv igen om lidt
        }
    }

    public void Dispose()
    {
        _stop.Set();
        _thread.Join(2000); _fast.Join(1000); _side.Join(1000);
    }
}
