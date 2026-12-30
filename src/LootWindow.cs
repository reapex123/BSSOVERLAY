using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BssOverlay;

/// <summary>Det, man har fået, på skærmen: enten waxes eller de ting, man har valgt på Macro-siden.</summary>
public sealed class LootWindow : FloatingWindow
{
    private const double Wide = 236;
    private readonly Settings _settings; private readonly bool _macro;
    private readonly Viewbox _scale; private readonly StackPanel _rows = new();
    private string _state = "";

    /// <param name="macro">Sandt: Macro-tingene. Falsk: waxes.</param>
    public LootWindow(Settings settings, bool macro)
    {
        _settings = settings; _macro = macro; Title = macro ? "BSS Boost Overlay macro" : "BSS Boost Overlay wax";
        var head = new Grid { Margin = new Thickness(0, 0, 0, 3) };
        head.Children.Add(new Outlined(macro ? "MACRO" : "WAX", 20, FontWeights.Black) { HorizontalAlignment = HorizontalAlignment.Left });
        var all = new StackPanel(); all.Children.Add(head); all.Children.Add(_rows);
        _scale = new Viewbox { Child = new Border { Child = all, Width = Wide, Padding = new Thickness(19, 13, 19, 14), CornerRadius = new CornerRadius(30), BorderThickness = new Thickness(3), BorderBrush = Theme.Accent, Background = Theme.TileBack } };
        Body = _scale; PlaceLoot();
    }

    public void PlaceLoot()
    {
        double high = SystemParameters.PrimaryScreenHeight;
        if (_macro) Place(_settings.MacroLeft, _settings.MacroTop, 364, high * 0.42); else Place(_settings.WaxLeft, _settings.WaxTop, 364, high * 0.2);
    }

    protected override void Moved(double left, double top)
    {
        if (_macro) (_settings.MacroLeft, _settings.MacroTop) = (left, top); else (_settings.WaxLeft, _settings.WaxTop) = (left, top);
    }

    public void Update(LootLog log, bool game)
    {
        bool show = Moving || ((_macro ? _settings is { ShowMacro: true, TrackMacro: true } : _settings is { ShowWax: true, TrackWax: true }) && (game || _settings.Demo));
        if (show)
        {
            _scale.Width = Wide * (_macro ? _settings.MacroSize : _settings.WaxSize) / 100;
            string picked = _macro ? string.Join(',', _settings.MacroItems) : "";
            string state = _settings.Demo ? "demo|" + picked : $"{log.Version}|{log.Tens}|{picked}";
            if (state != _state) { _state = state; Fill(_settings.Demo ? Example() : log.Now()); }
        }
        if (show != IsVisible) { if (show) Show(); else Hide(); }
    }

    private void Fill(LootLog.Data data)
    {
        var list = _macro ? data.Tracked(_settings.MacroItems) : data.AllWaxes();
        _rows.Children.Clear();
        foreach (var (name, count) in list)
        {
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            var number = new Outlined(LootLog.Text(count), 18, FontWeights.Black); DockPanel.SetDock(number, Dock.Right); row.Children.Add(number);
            var pic = ItemPicture.Of(name, 26); pic.Margin = new Thickness(0, 0, 7, 0); DockPanel.SetDock(pic, Dock.Left); row.Children.Add(pic); number.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(new Viewbox { Child = new Outlined(name, 16), Height = 20, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center });
            _rows.Children.Add(row);
        }
        if (list.Count == 0) _rows.Children.Add(new Outlined("Pick items in the menu", 14) { HorizontalAlignment = HorizontalAlignment.Left });
    }

    private LootLog.Data Example()
    {
        var d = new LootLog.Data { Watched = 3600 }; int k = 0;
        foreach (string w in Gain.Waxes) d.Waxes[w] = new[] { 24, 9, 5, 2 }[k++ % 4];
        k = 0; foreach (string m in _settings.MacroItems) d.Others[m] = 12 + 31 * (k++ % 7);
        return d;
    }

    private static readonly Dictionary<string, Brush> Colors = new()
    {
        ["Soft Wax"] = Tile.Frozen(0xFF, 0xE0, 0x8A), ["Hard Wax"] = Tile.Frozen(0xB9, 0x72, 0x2D), ["Swirled Wax"] = Tile.Frozen(0xE8, 0x7B, 0xD0), ["Caustic Wax"] = Tile.Frozen(0x8F, 0xD9, 0x2F)
    };
    private static readonly Brush Unknown = Tile.Frozen(0x9A, 0xA7, 0xAF), Edge = Tile.Frozen(0x16, 0x22, 0x2B);
    internal static System.Windows.Shapes.Ellipse Dot(string wax, double size) => new() { Width = size, Height = size, Fill = Colors.GetValueOrDefault(wax, Unknown), Stroke = Edge, StrokeThickness = size / 10, VerticalAlignment = VerticalAlignment.Center };
}
