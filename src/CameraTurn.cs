using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Input;

namespace BssOverlay;

/// <summary>
/// 45° turn: brugeren vælger to taster, og hver gang han trykker på en af dem, trykker BSS Boost Overlay komma eller punktum i spillet.
/// Ét tryk giver ét tryk. Den her del gør aldrig noget af sig selv og kun, når Roblox er det forreste vindue. Det eneste, der trykker af sig selv, er StingerMacro.cs.
/// Der er ingen lytter på hele tastaturet: Windows giver kun besked om netop de valgte taster, og kun mens spillet er fremme.
/// </summary>
public sealed class CameraTurn : IDisposable
{
    public const int Comma = 0xBC, Period = 0xBE;
    private const int CommaScan = 0x33, PeriodScan = 0x34, WmHotkey = 0x0312, NoRepeat = 0x4000, Shift = 4;
    private const int Middle = 4, Side1 = 5, Side2 = 6;

    private readonly Thread _thread;
    private readonly Func<bool> _inGame;
    private readonly Action<bool> _turn;
    private volatile bool _stop, _pause;
    private volatile int _left, _right;

    /// <summary>Kunne en af tasterne ikke bruges, fordi et andet program har den?</summary>
    public bool Taken => _taken;
    private volatile bool _taken;

    /// <param name="inGame">Er spillet det forreste vindue?</param>
    /// <param name="turn">Drej til venstre (sandt) eller højre (falsk). Kan skiftes ud i test.</param>
    public CameraTurn(Func<bool>? inGame = null, Action<bool>? turn = null)
    {
        _inGame = inGame ?? RobloxInFront; _turn = turn ?? Press;
        _thread = new Thread(Loop) { IsBackground = true, Name = "45 degree turn" };
        _thread.Start();
    }

    /// <summary>Hvilke taster drejer? 0 er ingen.</summary>
    public void Use(int left, int right) { _left = Usable(left) ? left : 0; _right = Usable(right) && right != left ? right : 0; }

    /// <summary>Sandt, mens brugeren er ved at vælge en ny taste.</summary>
    public bool Pause { set => _pause = value; }

    /// <summary>Taster, som spillet eller BSS Boost Overlay selv skal bruge, kan ikke vælges.</summary>
    public static string? Refuse(int key)
    {
        if (key is Comma or Period) return "That one already turns the camera. Pick another.";
        var k = KeyInterop.KeyFromVirtualKey(key);
        if (key is 1 or 2) return "Left and right click can't be used.";
        if (k is Key.W or Key.A or Key.S or Key.D or Key.Space or Key.E or Key.Enter or Key.Tab or Key.Escape or Key.Oem2 || key is >= 0x30 and <= 0x39) return "Bee Swarm uses that one. Pick another.";
        if (k is Key.F6 or Key.F7 or Key.F8 or Key.F9 or Key.F10) return "BSS Boost Overlay uses that one. Pick another.";
        if (k is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.System or Key.CapsLock or Key.F4 or Key.F12 || key is >= 0x10 and <= 0x12) return "That one can't be used. Pick another.";
        return key is > 0 and < 0xFF && (IsMouse(key) || k != Key.None) ? null : "That one can't be used. Pick another.";
    }

    public static bool Usable(int key) => key != 0 && Refuse(key) is null;
    private static bool IsMouse(int key) => key is Middle or Side1 or Side2;

    public static string Name(int key)
    {
        if (key == 0) return "Not set";
        if (IsMouse(key)) return key == Middle ? "Middle mouse" : key == Side1 ? "Mouse side 1" : "Mouse side 2";
        var k = KeyInterop.KeyFromVirtualKey(key);
        if (k is >= Key.NumPad0 and <= Key.NumPad9) return "Num " + (k - Key.NumPad0);
        if (k is Key.Left or Key.Right or Key.Up or Key.Down) return "Arrow " + k.ToString().ToLowerInvariant();
        // Tegnet, der står på tasten på netop det her tastatur, fx Æ.
        int c = MapVirtualKey(key, 2) & 0xFFFF;
        return c > 32 && !(k is >= Key.F1 and <= Key.F24) && !(k is Key.Multiply or Key.Add or Key.Subtract or Key.Divide or Key.Decimal) ? char.ToUpperInvariant((char)c).ToString() : k.ToString();
    }

    private void Loop()
    {
        var held = new HashSet<int>(); bool front = false; int left = 0, right = 0; long nextLook = 0;
        void Release() { for (int id = 1; id <= 4; id++) UnregisterHotKey(IntPtr.Zero, id); }
        bool Take(int id, int key)
        {
            if (key == 0 || IsMouse(key)) return true;
            bool ok = RegisterHotKey(IntPtr.Zero, id, NoRepeat, key);
            RegisterHotKey(IntPtr.Zero, id + 2, NoRepeat | Shift, key); // virker også, mens man holder Shift nede
            return ok;
        }
        try
        {
            while (!_stop)
            {
                long now = Environment.TickCount64;
                if (now >= nextLook)
                {
                    nextLook = now + 60;
                    int l = _left, r = _right; bool f = (l | r) != 0 && !_pause && _inGame();
                    if (f != front || l != left || r != right)
                    {
                        Release(); (front, left, right) = (f, l, r); held.Clear();
                        if (front) { _taken = !(Take(1, left) & Take(2, right)); foreach (int k in new[] { left, right }) if (IsMouse(k) && GetAsyncKeyState(k) < 0) held.Add(k); }
                    }
                }
                // Windows kan melde en tast, der holdes nede, igen, hvis man rammer en anden tast imens. Derfor tæller den først igen, når den har været sluppet.
                held.RemoveWhere(k => !IsMouse(k) && GetAsyncKeyState(k) >= 0);
                while (PeekMessage(out var m, IntPtr.Zero, 0, 0, 1))
                {
                    if (m.Message != WmHotkey || !front) continue;
                    bool toLeft = (m.W.ToInt64() & 1) == 1;
                    if (held.Add(toLeft ? left : right) && _inGame()) _turn(toLeft);
                }
                bool mouse = front && (IsMouse(left) || IsMouse(right));
                // Museknapperne på siden kan Windows ikke give besked om, så dem kigger vi på. Kun de valgte, og kun i spillet.
                if (mouse)
                    foreach (int k in new[] { left, right })
                        if (IsMouse(k)) { if (GetAsyncKeyState(k) >= 0) held.Remove(k); else if (held.Add(k) && _inGame()) _turn(k == left); }
                MsgWaitForMultipleObjects(0, IntPtr.Zero, false, mouse || held.Count > 0 ? 8u : (left | right) != 0 ? 60u : 250u, 0x04FF);
            }
        }
        finally { Release(); }
    }

    public void Dispose() { _stop = true; _thread.Join(600); }

    // Hver tråd har sin egen, for både 45° turn og Hotbar macro spørger.
    [ThreadStatic] private static IntPtr _known; [ThreadStatic] private static bool _isRoblox;
    internal static bool RobloxInFront()
    {
        var h = ScreenGrab.Foreground(); if (h == IntPtr.Zero) return false;
        if (h != _known) { _isRoblox = ScreenGrab.IsRoblox(h); _known = h; }
        return _isRoblox;
    }

    /// <summary>Et helt almindeligt tastetryk: ned, et øjeblik, og op igen.</summary>
    /// <summary>Hvilke tegn giver de to taster på det her tastatur? Skal være komma og punktum.</summary>
    internal static (int Left, int Right) Sends => (MapVirtualKey(CommaScan, 1), MapVirtualKey(PeriodScan, 1));

    internal static void Press(bool left) => PressScan(left ? CommaScan : PeriodScan);

    internal static void PressScan(int scan)
    {
        Send(scan, false); Thread.Sleep(35); Send(scan, true);
    }

    private static void Send(int scan, bool up)
    {
        var input = new INPUT { Type = 1, Scan = (ushort)scan, Flags = 0x0008u | (up ? 0x0002u : 0u) };
        SendInput(1, [input], Marshal.SizeOf<INPUT>());
    }

    // Som INPUT med KEYBDINPUT i Windows på 64 bit. Unionen er så stor som MOUSEINPUT, altså 40 byte i alt.
    [StructLayout(LayoutKind.Explicit, Size = 40)] private struct INPUT { [FieldOffset(0)] public uint Type; [FieldOffset(8)] public ushort Key; [FieldOffset(10)] public ushort Scan; [FieldOffset(12)] public uint Flags; [FieldOffset(16)] public uint Time; [FieldOffset(24)] public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] private struct MSG { public IntPtr Window; public uint Message; public IntPtr W, L; public uint Time; public int X, Y; }
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, INPUT[] inputs, int size);
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr h, int id, int mods, int vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] private static extern bool PeekMessage(out MSG m, IntPtr h, uint min, uint max, uint remove);
    [DllImport("user32.dll")] private static extern uint MsgWaitForMultipleObjects(uint count, IntPtr handles, bool all, uint wait, uint mask);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern int MapVirtualKey(int code, int type);
}
