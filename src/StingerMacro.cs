using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BssOverlay;

/// <summary>
/// Hotbar macro: trykker på det slot, brugeren har valgt (tænkt til Stingers), hver gang der er gået så mange sekunder, som brugeren har valgt.
/// Det er det eneste sted, BSS Boost Overlay trykker af sig selv. Den er altid slukket, når BSS Boost Overlay åbner, og skal startes af brugeren.
/// Den trykker kun på den ene tast (1-7), og kun mens Roblox er det forreste vindue.
/// </summary>
public sealed class StingerMacro : IDisposable
{
    public const int Slots = 7, Shortest = 1, Longest = 120;
    /// <summary>Så længe skal spillet have været fremme, før der trykkes, så et hurtigt skift mellem vinduer ikke giver et tryk.</summary>
    internal const double Settle = 0.5;
    /// <summary>Har spillet været væk så længe, slukker den, så den ikke er glemt og tændt næste gang.</summary>
    internal const double GiveUp = 300;

    private readonly object _lock = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Func<bool> _inGame;
    private readonly Action<int> _press;
    private readonly Thread? _thread;
    private volatile bool _stop;
    private bool _on; private int _slot, _every = 10, _count;
    private double _last = double.NegativeInfinity, _front = double.NaN, _away = double.NaN, _refused = double.NegativeInfinity;

    /// <param name="inGame">Er spillet det forreste vindue?</param>
    /// <param name="press">Tryk på slottet. Kan skiftes ud i test.</param>
    /// <param name="run">Falsk i test, hvor uret styres udefra.</param>
    public StingerMacro(Func<bool>? inGame = null, Action<int>? press = null, bool run = true)
    {
        _inGame = inGame ?? CameraTurn.RobloxInFront; _press = press ?? Press;
        if (!run) return;
        _thread = new Thread(Loop) { IsBackground = true, Name = "Hotbar macro" };
        _thread.Start();
    }

    public bool On { get { lock (_lock) return _on; } }
    /// <summary>Hvor mange gange der er trykket, siden den blev startet.</summary>
    public int Count { get { lock (_lock) return _count; } }
    /// <summary>Tændt, men spillet er ikke fremme.</summary>
    public bool Waiting { get { lock (_lock) return _on && double.IsNaN(_front); } }
    /// <summary>Brugeren prøvede lige at starte den uden at have valgt et slot.</summary>
    public bool NeedsSlot { get { lock (_lock) return _clock.Elapsed.TotalSeconds - _refused < 4; } }
    /// <summary>Sekunder til næste tryk.</summary>
    public double Left => LeftAt(_clock.Elapsed.TotalSeconds);
    internal double LeftAt(double now) { lock (_lock) return Math.Clamp(_last + _every - now, 0, _every); }

    public void Use(int slot, int every)
    {
        lock (_lock)
        {
            _slot = slot is >= 1 and <= Slots ? slot : 0; _every = Math.Clamp(every, Shortest, Longest);
            if (_slot == 0) _on = false;
        }
    }

    /// <summary>Tænd eller sluk. Det første tryk kommer med det samme, når spillet er fremme.</summary>
    public void Toggle()
    {
        lock (_lock)
        {
            if (_on) { _on = false; return; }
            if (_slot == 0) { _refused = _clock.Elapsed.TotalSeconds; return; }
            // Slukker og tænder man hurtigt, skal der stadig gå den valgte tid, så der ikke ryger en ekstra Stinger. Derfor bliver _last stående.
            _refused = double.NegativeInfinity; _on = true; _count = 0; _front = _away = double.NaN;
        }
    }

    /// <summary>Skal der trykkes nu? Hele reglen er her, så den kan testes uden at vente og uden at trykke.</summary>
    internal int Step(double now, bool inFront)
    {
        lock (_lock)
        {
            if (!_on) return 0;
            if (!inFront)
            {
                _front = double.NaN; if (double.IsNaN(_away)) _away = now;
                if (now - _away > GiveUp) _on = false;
                return 0;
            }
            _away = double.NaN; if (double.IsNaN(_front)) _front = now;
            // Var spillet væk, trykkes der én gang bagefter og ikke alle de gange, der blev sprunget over.
            if (now - _front < Settle || now - _last < _every) return 0;
            _last = now; _count++; return _slot;
        }
    }

    private void Loop()
    {
        while (!_stop)
        {
            bool on = On;
            if (on && Step(_clock.Elapsed.TotalSeconds, _inGame()) is > 0 and var slot) _press(slot);
            Thread.Sleep(on ? 20 : 100);
        }
    }

    /// <summary>Taltasterne 1-7 over bogstaverne har numrene 2-8 på alle tastaturer.</summary>
    internal static int Scan(int slot) => slot + 1;
    private static void Press(int slot) => CameraTurn.PressScan(Scan(slot));

    public void Dispose() { lock (_lock) _on = false; _stop = true; _thread?.Join(600); }
}

/// <summary>Et lille skilt på skærmen, så man altid kan se, at Hotbar macro er tændt.</summary>
public sealed class StingerMacroWindow : FloatingWindow
{
    private readonly Settings _settings;
    private readonly Outlined _text = new("", 20, FontWeights.Black);

    public StingerMacroWindow(Settings settings)
    {
        _settings = settings; Title = "BSS Boost Overlay hotbar macro"; KeepInCorner();
        Body = new Border { Child = _text, Padding = new Thickness(12, 6, 12, 5), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(3), BorderBrush = Theme.Accent, Background = Theme.TileBack };
        PlaceSign();
    }

    public void PlaceSign() => Place(_settings.AutoStingerLeft, _settings.AutoStingerTop, 24, SystemParameters.PrimaryScreenHeight * 0.36);
    protected override void Moved(double left, double top) { _settings.AutoStingerLeft = left; _settings.AutoStingerTop = top; }

    internal static string Say(StingerMacro macro) => macro.NeedsSlot ? "Pick a slot in BSS Boost Overlay first" : !macro.On ? "Hotbar macro" : macro.Waiting ? "Hotbar macro paused" : $"Hotbar macro {Math.Ceiling(macro.Left):0}s";

    public void Update(StingerMacro macro)
    {
        bool show = Moving || macro.On || macro.NeedsSlot;
        if (show) _text.Text = Say(macro);
        if (show != IsVisible) { if (show) Show(); else Hide(); }
    }
}
