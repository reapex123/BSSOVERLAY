using System;
using System.Collections.Generic;

namespace BssOverlay;

/// <summary>
/// Tæller honningen i et boost ud fra det beløb, der står i spillet. Et beløb tæller først, når det næste passer med det, eller når det har stået lidt.
/// Så kan et fejllæst ciffer aldrig blive til honning, man har tjent eller brugt. Det højeste pr. sekund er det mest, der er kommet ind på ét sekund.
/// </summary>
public sealed class HoneyCount
{
    /// <summary>Så længe skal et beløb stå, før det tæller af sig selv. Og så længe kan et spring fortrydes igen.</summary>
    private const double Stands = 1.5, Regret = 4, Tick = 0.25;
    private long? _next; private double _nextAt, _nextSeen, _endSeen, _rate;
    private long _biggest;
    private (double At, long From, long Size, int Points) _up, _down;
    private readonly List<(double At, double Made)> _points = [];

    public long? Start { get; private set; }
    public long? End { get; private set; }
    public long Spent { get; private set; }
    /// <summary>Mest honning på ét sekund.</summary>
    public long Peak { get; private set; }

    public void Clear() { Start = End = _next = null; Spent = Peak = _biggest = 0; _rate = 0; _up = _down = default; _points.Clear(); }

    /// <param name="rate">Spillets eget tal pr. sekund. Det siger, hvor store spring der er til at tro på.</param>
    public void Feed(long? honey, long? rate, double now)
    {
        if (rate is { } r) _rate = Math.Max(r, _rate * 0.98);
        if (honey is not { } h) return;
        if (h == End && _next != h) { _next = h; _nextAt = _nextSeen = _endSeen = now; return; }
        if (_next is { } n && h != n && h > n && h - n <= Math.Max(Math.Max(n / 50, 1_000_000), _rate * 10)) Count(n, _nextAt, _nextSeen);
        if (h != _next) { _next = h; _nextAt = now; }
        _nextSeen = now;
        if (h == End) _endSeen = now; else if (now - _nextAt >= Stands) Count(h, _nextAt, now);
    }

    /// <summary>Boostet er slut. Det sidste beløb når ikke at blive bekræftet, så det tæller kun, hvis springet ligner de andre.</summary>
    public void Finish() { if (_next is { } n && End is { } e && n > e && n - e <= 2 * _biggest) Count(n, _nextAt, _nextSeen); }

    private void Count(long h, double at, double seen)
    {
        if (h == End) return;
        if (End is not { } old) { Start = End = h; _endSeen = seen; _points.Add((at, 0)); return; }
        if (h > old)
        {
            // Beløbet var fejllæst for lavt og er nu tilbage: så er der ikke brugt noget.
            if (_down.Size > 0 && at - _down.At < Regret && h >= _down.From && h - old >= _down.Size) { Spent -= _down.Size; Undo(_down.Points); _down = default; }
            else { if (_up.Size == 0 || at - _up.At > Regret || h - old >= _up.Size) _up = (at, old, h - old, _points.Count); _biggest = Math.Max(_biggest, h - old); }
        }
        else if (_up.Size > 0 && at - _up.At < Regret && h >= _up.From && old - h <= _up.Size) { Undo(_up.Points); _up = default; } // fejllæst for højt
        else { Spent += old - h; _down = (at, old, old - h, _points.Count); }
        End = h; double made = h - Start!.Value + Spent, last = _points[^1].At, before = _points[^1].Made;
        // Spillet skriver et nyt beløb ca. fire gange i sekundet, så honningen er kommet i løbet af det stykke.
        double from = Math.Min(_endSeen, at - Tick); if (from > last && at > last) Add(from, before);
        if (at > _points[^1].At) Add(at, made); else _points[^1] = (_points[^1].At, made);
        _endSeen = seen;
    }

    private void Undo(int count)
    {
        var keep = _points.GetRange(0, Math.Clamp(count, 1, _points.Count)); _points.Clear(); Peak = 0;
        foreach (var (at, made) in keep) if (_points.Count == 0) _points.Add((at, made)); else Add(at, made);
        _endSeen = _points[^1].At; // honningen siden da er kommet jævnt og ikke i ét hop
    }

    private void Add(double at, double made)
    {
        double before = _points[^1].At; _points.Add((at, made));
        double best = made - At(at - 1);
        for (int i = _points.Count - 2; i >= 0 && _points[i].At > before - 1; i--) if (_points[i].At + 1 <= at) best = Math.Max(best, At(_points[i].At + 1) - _points[i].Made);
        Peak = Math.Max(Peak, (long)best);
    }

    private double At(double t)
    {
        for (int i = _points.Count - 1; i > 0; i--)
            if (_points[i - 1].At <= t) { var (a, x) = _points[i - 1]; var (b, y) = _points[i]; return t >= b ? y : x + (y - x) * (t - a) / (b - a); }
        return _points[0].Made;
    }
}