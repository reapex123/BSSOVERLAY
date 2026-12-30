using System;
using System.Runtime.InteropServices;
using System.Threading;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using D = System.Drawing;

namespace BssOverlay;

/// <summary>
/// Billedet af Roblox-vinduet alene, uden det, der ligger oven på. Det er den samme funktion i Windows, som optageprogrammer bruger til at optage ét vindue.
/// Windows giver et færdigt billede; spillets proces bliver ikke åbnet eller rørt. Bruges kun, mens noget ligger oven på et sted, der skal læses.
/// </summary>
internal sealed unsafe class WindowGrab : IDisposable
{
    /// <summary>Så længe bliver den ved, efter at der ikke er brug for den mere, så den ikke tænder og slukker hele tiden.</summary>
    private const long KeepMs = 8000, RetryMs = 10000, FreshMs = 1000;
    private readonly object _lock = new();
    private IntPtr _window, _device, _context, _staging;
    private IDirect3DDevice? _winrt;
    private Direct3D11CaptureFramePool? _pool;
    private GraphicsCaptureSession? _session;
    private GraphicsCaptureItem? _item;
    private Direct3D11CaptureFrame? _frame;
    private SizeInt32 _size;
    private int _stageW, _stageH;
    private long _wanted, _failedAt = long.MinValue / 2, _frameAt = long.MinValue / 2;
    private readonly Timer _idle;

    public WindowGrab() => _idle = new Timer(_ => { lock (_lock) if (_session is not null && Environment.TickCount64 - _wanted > KeepMs) Stop(); }, null, 2000, 2000);

    /// <summary>Windows 10 tegner en gul kant om et vindue, der læses sådan. Kanten kan først slås fra i Windows 11.</summary>
    public static bool Supported { get; } = Environment.OSVersion.Version.Build >= 22000 && Check();
    private static bool Check() { try { return GraphicsCaptureSession.IsSupported(); } catch (Exception e) when (e is COMException or TypeLoadException) { return false; } }

    /// <summary>Er der et nyt billede af netop dette vindue? Starter, hvis den ikke er i gang; så går der et øjeblik, før svaret er ja.</summary>
    public bool Ready(IntPtr window)
    {
        if (!Supported || window == IntPtr.Zero) return false;
        lock (_lock)
        {
            long now = Environment.TickCount64; _wanted = now;
            if (_window != window) Stop();
            if (_session is null)
            {
                if (now - _failedAt < RetryMs) return false;
                try { Start(window); } catch (Exception e) when (e is COMException or InvalidCastException or ArgumentException or UnauthorizedAccessException or NotSupportedException) { Stop(); _failedAt = now; }
                return false;
            }
            return _frame is not null && now - _frameAt < FreshMs;
        }
    }

    /// <summary>Kopierer et stykke af vinduet. Falsk, når det ikke kan lade sig gøre lige nu.</summary>
    public bool Copy(D.Rectangle screen, int[] to)
    {
        lock (_lock)
        {
            if (_frame is null || Environment.TickCount64 - _frameAt > FreshMs) return false;
            // Billedet begynder ved vinduets synlige kant, også med titellinjen.
            if (DwmGetWindowAttribute(_window, 9, out RECT edge, sizeof(RECT)) != 0) return false;
            int x = screen.X - edge.Left, y = screen.Y - edge.Top; var full = _frame.ContentSize;
            if (x < 0 || y < 0 || x + screen.Width > Math.Min(full.Width, _size.Width) || y + screen.Height > Math.Min(full.Height, _size.Height)) return false;
            IntPtr texture = IntPtr.Zero;
            try
            {
                texture = Texture(_frame.Surface); Stage(screen.Width, screen.Height);
                var box = stackalloc uint[] { (uint)x, (uint)y, 0, (uint)(x + screen.Width), (uint)(y + screen.Height), 1 };
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, uint, uint, uint, IntPtr, uint, uint*, void>)Slot(_context, 46))(_context, _staging, 0, 0, 0, 0, texture, 0, box);
                MAPPED map; Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, uint, uint, MAPPED*, int>)Slot(_context, 14))(_context, _staging, 0, 1, 0, &map));
                try
                {
                    for (int row = 0; row < screen.Height; row++)
                    {
                        var line = new ReadOnlySpan<int>((byte*)map.Data + (long)row * map.RowPitch, screen.Width); var into = to.AsSpan(row * screen.Width, screen.Width);
                        for (int i = 0; i < line.Length; i++) into[i] = line[i] | 255 << 24;
                    }
                }
                finally { ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, void>)Slot(_context, 15))(_context, _staging, 0); }
                return true;
            }
            catch (Exception e) when (e is COMException or InvalidCastException or ArgumentException or ObjectDisposedException) { Stop(); _failedAt = Environment.TickCount64; return false; } // fx når skærmkortet bliver nulstillet
            finally { if (texture != IntPtr.Zero) Marshal.Release(texture); }
        }
    }

    private void Start(IntPtr window)
    {
        _window = window;
        Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out _device, out _, out _context));
        Guid dxgi = new("54ec77fa-1377-44e6-8c32-88fd5f44c84c"); Marshal.ThrowExceptionForHR(Marshal.QueryInterface(_device, in dxgi, out IntPtr card));
        try { Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(card, out IntPtr made)); try { _winrt = WinRT.MarshalInterface<IDirect3DDevice>.FromAbi(made); } finally { Marshal.Release(made); } }
        finally { Marshal.Release(card); }

        const string name = "Windows.Graphics.Capture.GraphicsCaptureItem"; Guid interop = new("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), kind = new("79c3f95b-31f7-4ec2-a464-632ef5d30760");
        Marshal.ThrowExceptionForHR(WindowsCreateString(name, name.Length, out IntPtr text)); IntPtr factory = IntPtr.Zero;
        try
        {
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(text, in interop, out factory));
            IntPtr item; Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, Guid*, IntPtr*, int>)Slot(factory, 3))(factory, window, &kind, &item));
            try { _item = GraphicsCaptureItem.FromAbi(item); } finally { Marshal.Release(item); }
        }
        finally { _ = WindowsDeleteString(text); if (factory != IntPtr.Zero) Marshal.Release(factory); }

        _size = _item.Size; _pool = Direct3D11CaptureFramePool.CreateFreeThreaded(_winrt, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, _size); _pool.FrameArrived += Arrived;
        _session = _pool.CreateCaptureSession(_item); if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041)) _session.IsCursorCaptureEnabled = false; NoBorder(_session); _session.StartCapture();
    }

    private void Arrived(Direct3D11CaptureFramePool pool, object _)
    {
        lock (_lock)
        {
            if (pool != _pool) return;
            try
            {
                if (pool.TryGetNextFrame() is not { } next) return;
                _frame?.Dispose(); _frame = next; _frameAt = Environment.TickCount64; var size = next.ContentSize;
                if (size.Width == _size.Width && size.Height == _size.Height || size.Width < 1 || size.Height < 1) return;
                // Vinduet har fået en ny størrelse.
                _frame.Dispose(); _frame = null; _size = size; pool.Recreate(_winrt!, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, size);
            }
            catch (Exception e) when (e is COMException or ObjectDisposedException) { Stop(); _failedAt = Environment.TickCount64; }
        }
    }

    private static void NoBorder(GraphicsCaptureSession session)
    {
        using var own = ((WinRT.IWinRTObject)session).NativeObject.As<WinRT.Interop.IUnknownVftbl>(new Guid("f2cdd966-22ae-5ea1-9596-3a289344c3be"));
        Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<IntPtr, byte, int>)Slot(own.ThisPtr, 7))(own.ThisPtr, 0));
    }

    private static IntPtr Texture(IDirect3DSurface surface)
    {
        using var access = ((WinRT.IWinRTObject)surface).NativeObject.As<WinRT.Interop.IUnknownVftbl>(new Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"));
        Guid kind = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c"); IntPtr texture;
        Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)Slot(access.ThisPtr, 3))(access.ThisPtr, &kind, &texture)); return texture;
    }

    /// <summary>Det stykke hukommelse, processoren kan læse. Det vokser kun, så de tre læsere kan dele det.</summary>
    private void Stage(int w, int h)
    {
        if (_staging != IntPtr.Zero && w <= _stageW && h <= _stageH) return;
        if (_staging != IntPtr.Zero) { Marshal.Release(_staging); _staging = IntPtr.Zero; }
        _stageW = Math.Max(w, _stageW); _stageH = Math.Max(h, _stageH);
        var about = stackalloc uint[] { (uint)_stageW, (uint)_stageH, 1, 1, 87, 1, 0, 3, 0, 0x20000, 0 }; IntPtr made;
        Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<IntPtr, uint*, void*, IntPtr*, int>)Slot(_device, 5))(_device, about, null, &made)); _staging = made;
    }

    private void Stop()
    {
        if (_pool is not null) _pool.FrameArrived -= Arrived;
        _frame?.Dispose(); _frame = null; _session?.Dispose(); _session = null; _pool?.Dispose(); _pool = null; _item = null; (_winrt as IDisposable)?.Dispose(); _winrt = null;
        if (_staging != IntPtr.Zero) { Marshal.Release(_staging); _staging = IntPtr.Zero; }
        if (_context != IntPtr.Zero) { Marshal.Release(_context); _context = IntPtr.Zero; }
        if (_device != IntPtr.Zero) { Marshal.Release(_device); _device = IntPtr.Zero; }
        _stageW = _stageH = 0; _window = IntPtr.Zero;
    }

    public void Dispose() { _idle.Dispose(); lock (_lock) Stop(); }

    private static IntPtr Slot(IntPtr o, int index) => (*(IntPtr**)o)[index];
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MAPPED { public IntPtr Data; public uint RowPitch, DepthPitch; }
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int what, out RECT r, int size);
    [DllImport("d3d11.dll")] private static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr software, uint flags, IntPtr levels, uint count, uint sdk, out IntPtr device, out int level, out IntPtr context);
    [DllImport("d3d11.dll")] private static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi, out IntPtr device);
    [DllImport("combase.dll")] private static extern int RoGetActivationFactory(IntPtr name, in Guid iid, out IntPtr factory);
    [DllImport("combase.dll", CharSet = CharSet.Unicode)] private static extern int WindowsCreateString(string s, int length, out IntPtr made);
    [DllImport("combase.dll")] private static extern int WindowsDeleteString(IntPtr s);
}
