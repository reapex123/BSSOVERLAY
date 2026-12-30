using System;
using System.Collections.Generic;

namespace BssOverlay;

/// <summary>
/// Det rigtige tal pr. sekund. Det tal, spillet selv viser, er udglattet: det falder kun langsomt mod nul og halter flere sekunder efter.
/// Målt på fem optagelser: spillets tal lå i snit 22-80 % fra den honning, der faktisk kom. Regner man udglatningen baglæns, er det 1-3 %.
/// Formlen er: det, man fik = Smooth * (tallet nu - tallet før) + tallet * tiden imellem.
/// </summary>
public sealed class TrueRate
{
    /// <summary>Så mange sekunder er spillets tal udglattet over. Målt mod honningen i alt.</summary>
    public const double Smooth = 9;
    /// <summary>"Lige nu" er de sidste tre sekunder.</summary>
    public const double Window = 3;
    private const double Fresh = 2, Gap = 2.5, Hold = 0.75, Keep = 20;

    private readonly record struct Step(double T, double Number, double Gain, int Run);
    private readonly List<Step> _steps = [];
    private long _value = -1; private int _times, _run, _odd;
    private double _since, _at = double.NegativeInfinity, _gain, _covered, _best;

    public void Clear() { _steps.Clear(); _value = -1; _times = _run = _odd = 0; _at = double.NegativeInfinity; _gain = _covered = _best = 0; }

    public void Feed(long? value, double now)
    {
        if (value is not { } v || v < 0) return;
        if (v != _value)
        {
            // Læses der for langsomt til at se et tal to gange, tæller det med, når det ligger tæt på det forrige.
            if (_times == 1 && _steps.Count > 0 && Math.Abs(_value - _steps[^1].Number) <= 0.1 * _steps[^1].Number) Accept(_value, _since);
            _value = v; _times = 1; _since = now;
        }
        else _times++;
        _at = now;
        if (_times == 2) Accept(v, _since);
        else if (_times > 2 && _steps.Count > 0 && _steps[^1].Number == v && now - _steps[^1].T > Hold) Accept(v, now);
    }

    private void Accept(double v, double t)
    {
        if (_steps.Count == 0 || t - _steps[^1].T > Gap) { Begin(v, t); return; }
        // Udglatningen gør, at tallet ikke kan falde hurtigere end det her. Gør det det alligevel, er et af de to tal læst forkert.
        if (v > 0 && !CanFollow(_steps[^1], v, t))
        {
            if (_steps.Count >= 2 && _steps[^2].Run == _steps[^1].Run && CanFollow(_steps[^2], v, t)) { _covered -= _steps[^1].T - _steps[^2].T; _gain = _steps[^2].Gain; _steps.RemoveAt(_steps.Count - 1); }
            else if (++_odd < 3) return;
            else { Begin(v, t); return; }
        }
        _odd = 0; var last = _steps[^1]; double time = t - last.T; if (time <= 0) return;
        // Det forrige tal er nu bekræftet, så nu kan det blive en rekord.
        _best = Math.Max(_best, Over(_steps.Count - 1, Window) ?? 0);
        // Har man ikke tjent noget længe, fjerner spillet tallet helt. Det er ikke noget, man har mistet.
        if (v > 0 || last.Number == 0) _gain += Smooth * (v - last.Number) + v * time;
        _covered += time; _steps.Add(new Step(t, v, _gain, _run));
        while (_steps.Count > 4 && _steps[1].T < t - Keep) _steps.RemoveAt(0);
    }

    private void Begin(double v, double t) { _odd = 0; _best = Math.Max(_best, _steps.Count > 0 ? Over(_steps.Count - 1, Window) ?? 0 : 0); _steps.Clear(); _steps.Add(new Step(t, v, _gain, ++_run)); }

    private static bool CanFollow(Step before, double v, double t) => v >= before.Number * Math.Exp(-(t - before.T + 0.25) / Smooth) * 0.985 - 2;

    /// <summary>Det rigtige tal pr. sekund over de sidste sekunder op til et af skiftene. null, når der ikke er set nok endnu.</summary>
    private double? Over(int end, double seconds)
    {
        var b = _steps[end];
        for (int i = end - 1; i >= 0; i--)
            if (b.T - _steps[i].T >= seconds - 0.1) return Math.Max(0, (b.Gain - _steps[i].Gain) / (b.T - _steps[i].T));
        return null;
    }

    /// <summary>Det, man tjener lige nu, eller null, når tallet ikke har kunnet læses et par sekunder.</summary>
    public long? Now(double now)
    {
        if (_steps.Count == 0 || now - _at > Fresh) return null;
        if (_steps[^1].Number == 0) return 0;
        return (long)Math.Round(Over(_steps.Count - 1, Window) ?? Over(_steps.Count - 1, 1.3) ?? _steps[^1].Number);
    }

    /// <summary>Det tal, der står i spillet.</summary>
    public long? InGame(double now) => _steps.Count == 0 || now - _at > Fresh ? null : (long)_steps[^1].Number;

    /// <summary>Alt det, man har fået, delt med den tid, tallet kunne læses.</summary>
    public long Average => _covered > 0 ? (long)Math.Max(0, _gain / _covered) : 0;

    /// <summary>De bedste tre sekunder.</summary>
    public long Best => (long)Math.Max(_best, _steps.Count > 0 ? Over(_steps.Count - 1, Window) ?? 0 : 0);
}
