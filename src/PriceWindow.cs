using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace BssOverlay;

/// <summary>
/// Hvad der skal slås op på BSS Values. BSS Boost Overlay henter og gemmer ingen priser: brugeren søger, og så åbnes deres egen side, som i en browser.
/// Deres vilkår forbyder programmer at hente priserne automatisk, så der må ikke læses tal ud af siden her uden deres tilladelse.
/// </summary>
public static class PriceSearch
{
    public const string Host = "bssmvalues.com";

    /// <summary>Navnene på spillets beequips. Bruges kun til at gætte, om der søges efter en beequip eller en sticker.</summary>
    private static readonly string[] Beequips =
    [
        "Autumn Sunhat", "Bandage", "Bang Snap", "Bead Lizard", "Beesmas Top", "Beesmas Tree Hat", "Beret", "Bottle Cap", "Bubble Light", "Camo Bandana", "Camphor Lip Balm", "Candy Ring",
        "Charm Bracelet", "Demon Talisman", "Electric Candle", "Elf Cap", "Festive Wreath", "Icicles", "Kazoo", "Lei", "Lump of Coal", "Paper Angel", "Paperclip", "Peppermint Antennas",
        "Pinecone", "Pink Eraser", "Pink Shades", "Poinsettia", "Reindeer Antlers", "Rose Headband", "Single Mitten", "Smiley Sticker", "Snow Globe", "Snow Tiara", "Sweatband", "Thimble",
        "Thumbtack", "Toy Drum", "Toy Horn", "Warm Scarf", "Whistle",
    ];

    /// <summary>"drum" og "toy d" er en beequip. "snow" er en sticker, for det kan også være Snow Cub.</summary>
    public static bool LooksLikeBeequip(string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 || words[^1].Length < (words.Length == 1 ? 3 : 1)) return false;
        return Beequips.Any(name =>
        {
            var parts = name.Split(' ');
            // Ordene skal stå i samme rækkefølge som i navnet, og ét ord alene skal være navnets sidste.
            for (int i = words.Length == 1 ? parts.Length - 1 : 0; i + words.Length <= parts.Length; i++)
                if (words.Select((w, n) => parts[i + n].StartsWith(w, StringComparison.OrdinalIgnoreCase)).All(ok => ok)) return true;
            return false;
        });
    }

    public static Uri Page(string text, bool beequip)
    {
        text = text.Trim();
        return new Uri($"https://{Host}/values/{(beequip ? "beequips" : "stickers")}" + (text.Length == 0 ? "" : "?q=" + Uri.EscapeDataString(text)));
    }

    /// <summary>Deres egen lommeregner: læg så mange ting sammen, man vil, og se om et bytte er fair. Den husker selv tingene til næste gang.</summary>
    public static readonly Uri Calculator = new($"https://{Host}/calculator");

    /// <summary>Kun BSS Values må vises i vinduet. Alt andet hører til i en rigtig browser.</summary>
    public static bool IsAllowed(string address) =>
        address == "about:blank" || (Uri.TryCreate(address, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.UserInfo.Length == 0
            && (u.Host.Equals(Host, StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith("." + Host, StringComparison.OrdinalIgnoreCase)));
}

/// <summary>Et lille vindue oven på spillet med et søgefelt og BSS Values' egen side. Lukkes det, lukkes browseren bag det også, så den ikke bruger noget.</summary>
public sealed class PriceWindow : Window
{
    private readonly Settings _settings;
    private readonly Action _saved;
    private readonly Border _hole = new() { Background = Tile.Frozen(0x1B, 0x1C, 0x1D), BorderBrush = Tile.Frozen(0x16, 0x22, 0x2B), BorderThickness = new Thickness(2) };
    private readonly TextBlock _note = new() { FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Theme.Ink, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly RadioButton _stickers, _beequips, _calculator;
    private readonly DispatcherTimer _wait = new() { Interval = TimeSpan.FromMilliseconds(550) };
    private WebView2? _web;
    private Uri? _shown;
    private const string Loading = "Loading ...";
    private bool _picked, _guessing, _closed;
    private readonly IntPtr _before = GetForegroundWindow();

    internal TextBox Field { get; }
    internal WebView2? Web => _web;
    internal bool Beequip => _beequips.IsChecked == true;
    internal bool Calculating => _calculator.IsChecked == true;
    internal string Note => _note.Text;

    /// <param name="styles">Menuens knapper og farver, så de to vinduer ligner hinanden.</param>
    public PriceWindow(Settings settings, ResourceDictionary styles, Action saved, string text = "", bool calculator = false)
    {
        _settings = settings; _saved = saved; Resources = styles;
        Title = "BSS Boost Overlay values"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.CanResize; Topmost = true; ShowInTaskbar = false;
        FontFamily = Outlined.Bss; FontWeight = FontWeights.SemiBold; FontSize = 15; Background = Theme.Board;
        MinWidth = 340; MinHeight = 320; Width = settings.PriceWidth; Height = settings.PriceHeight; WindowStartupLocation = WindowStartupLocation.Manual;
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 38, CornerRadius = new CornerRadius(10), GlassFrameThickness = new Thickness(0, 0, 0, 1), ResizeBorderThickness = new Thickness(6), UseAeroCaptionButtons = false });
        // Standardpladsen er til venstre og et stykke nede, så buff-rækken i toppen er fri.
        var area = SystemParameters.WorkArea; var spot = FloatingWindow.OnScreen(new System.Drawing.Point((int)Math.Clamp(settings.PriceLeft ?? area.Left + 24, -100000, 100000), (int)Math.Clamp(settings.PriceTop ?? area.Top + 160, -100000, 100000)));
        Left = spot.X; Top = spot.Y;

        var close = new Button { Content = MenuWindow.Glyph("\uE8BB", 10, null), Style = (Style)Resources["Caption"], ToolTip = "Close values" };
        System.Windows.Automation.AutomationProperties.SetName(close, "Close values");
        WindowChrome.SetIsHitTestVisibleInChrome(close, true); close.Click += (_, _) => Close(); DockPanel.SetDock(close, Dock.Right);
        var head = new DockPanel { LastChildFill = false, Margin = new Thickness(6, 2, 0, 6) };
        head.Children.Add(close); head.Children.Add(new MenuText("Values", 21) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 5, 0, 0) });

        Field = new TextBox { Text = text, MaxLength = 60, FontSize = 17, Style = (Style)Resources["Field"], VerticalContentAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(Field, "Search for a value");
        Field.TextChanged += (_, _) => { _picked = false; Guess(); _wait.Stop(); _wait.Start(); };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { e.Handled = true; Close(); }
            else if (e.Key == Key.Enter && Field.IsKeyboardFocusWithin) { e.Handled = true; Go(); }
        };
        _wait.Tick += (_, _) => Go();

        RadioButton Kind(string name)
        {
            var b = new RadioButton { Content = new TextBlock { Text = name, FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Theme.Ink, HorizontalAlignment = HorizontalAlignment.Center }, GroupName = "prices", Style = (Style)Resources["Choice"], Margin = new Thickness(2, 0, 2, 0) };
            System.Windows.Automation.AutomationProperties.SetName(b, name);
            b.Checked += (_, _) => { if (_guessing) return; _picked = true; Go(); };
            return b;
        }
        _stickers = Kind("Stickers"); _beequips = Kind("Beequips"); _calculator = Kind("Calculator");
        var kinds = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(-2, 6, -2, 6) };
        kinds.Children.Add(_stickers); kinds.Children.Add(_beequips); kinds.Children.Add(_calculator);

        var browser = new Button { Content = "Open in browser", Style = (Style)Resources["Plain"], FontSize = 13, Padding = new Thickness(9, 4, 9, 2), Margin = new Thickness(8, 0, 0, 0) };
        browser.Click += (_, _) => OpenOutside((_shown ?? Wanted).AbsoluteUri);
        DockPanel.SetDock(browser, Dock.Right);
        var foot = new DockPanel { Margin = new Thickness(2, 6, 0, 0) }; foot.Children.Add(browser); foot.Children.Add(_note);

        var all = new DockPanel { Margin = new Thickness(9, 5, 9, 9) };
        foreach (var top in new UIElement[] { head, Field, kinds }) { DockPanel.SetDock(top, Dock.Top); all.Children.Add(top); }
        DockPanel.SetDock(foot, Dock.Bottom); all.Children.Add(foot); all.Children.Add(_hole);
        Content = new Border { Child = all, Background = Theme.Board };

        if (calculator) { _guessing = true; _calculator.IsChecked = true; _guessing = false; } else Guess();
        Loaded += async (_, _) => { Focus(); await StartAsync(); };
        Closing += (_, _) =>
        {
            _closed = true; _wait.Stop();
            if (WindowState == WindowState.Normal && !FloatingWindow.OffScreen) { _settings.PriceLeft = Left; _settings.PriceTop = Top; _settings.PriceWidth = Width; _settings.PriceHeight = Height; }
            bool front = IsActive;
            _web?.Dispose(); _web = null;
            // Tilbage til det vindue, man kom fra. Som regel er det spillet.
            if (front && _before != IntPtr.Zero && !Settings.TestMode) SetForegroundWindow(_before);
            _saved();
        };
    }

    /// <summary>Klar til at skrive med det samme.</summary>
    public new void Focus()
    {
        if (Settings.TestMode) return;
        Activate(); SetForegroundWindow(new WindowInteropHelper(this).Handle);
        Keyboard.Focus(Field); Field.SelectAll();
    }

    public void Search(string text) { Field.Text = text; if (Calculating) { _picked = false; Guess(); } Go(); Focus(); }
    public void Calculate() { _calculator.IsChecked = true; Focus(); }

    private Uri Wanted => Calculating ? PriceSearch.Calculator : PriceSearch.Page(Field.Text, Beequip);

    private void Guess()
    {
        if (_picked) return;
        _guessing = true;
        bool beequip = Field.Text.Trim().Length == 0 ? Beequip : PriceSearch.LooksLikeBeequip(Field.Text);
        (beequip ? _beequips : _stickers).IsChecked = true;
        _guessing = false;
    }

    private void Go()
    {
        _wait.Stop();
        if (!Calculating && Field.Text.Trim().Length == 1) return;
        var page = Wanted;
        if (_web?.CoreWebView2 is not { } core || (page == _shown && (_note.Text == Loading || core.Source == page.AbsoluteUri))) return;
        _web.ZoomFactor = Calculating ? 0.65 : 0.8; // lommeregneren er høj, og summen skal helst kunne ses uden at rulle
        _shown = page; _note.Text = Loading; core.Navigate(page.AbsoluteUri);
    }

    internal static string DataFolder => Settings.TestMode
        ? Path.Combine(Path.GetTempPath(), "BssBoostOverlayTest", "Web")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BSS Boost Overlay", "Web");

    private async Task StartAsync()
    {
        _note.Text = "Starting ...";
        try
        {
            var surroundings = await CoreWebView2Environment.CreateAsync(null, DataFolder);
            if (_closed) return;
            var web = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.FromArgb(0x1B, 0x1C, 0x1D), AllowExternalDrop = false };
            _web = web; _hole.Child = web;
            await web.EnsureCoreWebView2Async(surroundings);
            if (_closed) return;
            var core = web.CoreWebView2; var s = core.Settings;
            // Siden får intet at vide om BSS Boost Overlay, og BSS Boost Overlay læser intet fra siden.
            s.AreDevToolsEnabled = false; s.AreHostObjectsAllowed = false; s.IsWebMessageEnabled = false; s.IsPasswordAutosaveEnabled = false; s.IsGeneralAutofillEnabled = false; s.IsStatusBarEnabled = false;
            core.NavigationStarting += (_, e) => { if (PriceSearch.IsAllowed(e.Uri)) return; e.Cancel = true; if (e.IsUserInitiated) OpenOutside(e.Uri); };
            core.NewWindowRequested += (_, e) => { e.Handled = true; if (e.IsUserInitiated) OpenOutside(e.Uri); };
            core.DownloadStarting += (_, e) => e.Cancel = true;
            core.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
            core.NavigationCompleted += async (_, e) =>
            {
                if (_closed) return;
                if (!e.IsSuccess && e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled) return;
                _note.Text = e.IsSuccess ? "Live from " + PriceSearch.Host : e.HttpStatusCode >= 400 ? $"The site answered with error {e.HttpStatusCode}" : "No connection to " + PriceSearch.Host;
                if (!e.IsSuccess) { _shown = null; return; }
                // Rul ned til resultaterne. Der læses ikke noget ud af siden.
                try { await core.ExecuteScriptAsync("(()=>{const f=()=>{const i=location.pathname=='/calculator'?[...document.querySelectorAll('main button')].find(b=>b.textContent.trim()=='Add item'):location.search.includes('q=')?document.querySelector('main input[placeholder^=\"Search\"]'):null;if(i)i.scrollIntoView({block:'start'});};f();setTimeout(f,350);})()"); }
                catch (Exception x) when (x is InvalidOperationException or COMException or ObjectDisposedException) { }
            };
            core.ProcessFailed += (_, _) => { if (!_closed) { _shown = null; _note.Text = "The page stopped. Search again."; } };
            Go();
        }
        catch (WebView2RuntimeNotFoundException) { if (!_closed) Missing("This PC is missing Microsoft Edge WebView2, which shows the page. Press \"Open in browser\" instead."); }
        catch (Exception x) when (x is COMException or IOException or UnauthorizedAccessException or InvalidOperationException or DllNotFoundException or ObjectDisposedException)
        {
            if (!_closed) Missing("The page could not be shown here. Press \"Open in browser\" instead.");
        }
    }

    private void Missing(string text)
    {
        _note.Text = "";
        _hole.Child = new TextBlock { Text = text, Foreground = Brushes.White, FontSize = 16, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(20), VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center };
    }

    /// <summary>Åbner en adresse i brugerens egen browser. Kun rigtige netadresser, så en side aldrig kan starte et program.</summary>
    private static void OpenOutside(string address)
    {
        if (Settings.TestMode || !Uri.TryCreate(address, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps) return;
        try { using var _ = Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); } catch (Win32Exception) { }
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
}
