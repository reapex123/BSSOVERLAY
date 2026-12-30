using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace BssOverlay;

/// <summary>Én flise: ikon, stacks i hjørnet, bjælke, stort tal og navn.</summary>
public sealed class Tile : Border
{
    private static readonly Brush
        Edge = Theme.Accent, Orange = Frozen(0xFF, 0x8A, 0x1E), Gold = Frozen(0xFF, 0xC8, 0x2E), Off = Theme.TileOff,
        DarkBack = Theme.TileBack, WarnBack = Frozen(0x8E, 0x3A, 0x10), Track = Theme.TileTrack;
    private const double IconSize = 66, BarWidth = 78;

    private readonly Outlined _value = new("", 29, FontWeights.Black), _stacks = new("", 25, FontWeights.Black), _label = new("", 14);
    private readonly Border _badge, _icon, _bar;

    public string Id { get; }

    public Tile(string id, string label)
    {
        Id = id;
        // Tegnes i fast størrelse og skaleres af en Viewbox, så alt følger flisestørrelsen.
        Width = 98; Height = 140; Margin = new Thickness(3);
        CornerRadius = new CornerRadius(12); BorderThickness = new Thickness(3.5);

        _icon = new Border { Width = IconSize, Height = IconSize, CornerRadius = new CornerRadius(9), Background = IconBrush(id), Margin = new Thickness(0, 7, 0, 0), VerticalAlignment = VerticalAlignment.Top };
        RenderOptions.SetBitmapScalingMode(_icon, BitmapScalingMode.HighQuality);

        _badge = new Border
        {
            Margin = new Thickness(0, 45, 9, 0), Child = _stacks, // i ikonets hjørne, som i spillet
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top
        };
        _bar = new Border { Height = 5, CornerRadius = new CornerRadius(2.5), HorizontalAlignment = HorizontalAlignment.Left };
        var track = new Border { Width = BarWidth, Height = 5, CornerRadius = new CornerRadius(2.5), Background = Track, Child = _bar, Margin = new Thickness(0, 78, 0, 0), VerticalAlignment = VerticalAlignment.Top };
        _value.Margin = new Thickness(0, 86, 0, 0); _value.HorizontalAlignment = HorizontalAlignment.Center; _value.VerticalAlignment = VerticalAlignment.Top;
        _label.Text = label; _label.VerticalAlignment = VerticalAlignment.Bottom; _label.Margin = new Thickness(1, 0, 1, 0); _label.HorizontalAlignment = HorizontalAlignment.Center;

        var grid = new Grid();
        foreach (UIElement e in new UIElement[] { _icon, track, _value, _label, _badge }) grid.Children.Add(e);
        Child = grid;
        ShowBuff(BuffState.Off, 0, true);
    }

    private static readonly System.Collections.Generic.Dictionary<string, ImageBrush> Brushes0 = []; // hvert ikon hentes kun én gang
    public static ImageBrush IconBrush(string id)
    {
        if (Brushes0.TryGetValue(id, out var ready)) return ready;
        var image = new BitmapImage();
        image.BeginInit(); image.StreamSource = Catalog.BigIconStream(id); image.CacheOption = BitmapCacheOption.OnLoad; image.EndInit(); image.Freeze();
        var brush = new ImageBrush(image) { Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality); brush.Freeze();
        return Brushes0[id] = brush;
    }

    public static string Number(int? n) => n?.ToString(CultureInfo.InvariantCulture) ?? "?";

    public bool IsOn { get; private set; }

    public void ShowBuff(BuffState s, double warnPercent, bool timed, bool percent = false, bool single = false, string? times = null)
    {
        bool warn = s.Active && timed && s.Fraction * 100 <= warnPercent;
        string stacks = percent ? Number(s.Stacks) + "%" : "x" + Number(s.Stacks);
        _value.Text = !s.Active ? "--" : !timed ? times ?? (single ? "ON" : stacks)
            : s.Seconds < 9.95 ? s.Seconds.ToString("0.0", CultureInfo.InvariantCulture) + "s"
            : Math.Round(s.Seconds).ToString(CultureInfo.InvariantCulture) + "s";
        _stacks.Text = stacks;
        Paint(s.Active, !s.Active ? Off : warn ? Orange : timed ? Edge : Gold, warn ? WarnBack : DarkBack, s.Fraction, s.Active && timed && s.Stacks != 1);
    }

    /// <param name="ready">Tælleren har intet tal i spillet, men lyser, når den er klar.</param>
    /// <param name="wait">Sekunder, til den er klar igen, hvis det vides.</param>
    public void ShowCounter(bool active, int? value, int max, bool ready = false, double? wait = null)
    {
        bool full = active && value >= max * 0.85;
        _value.Text = !active ? wait is > 0 ? Math.Ceiling(wait.Value).ToString(CultureInfo.InvariantCulture) + "s" : "--" : ready && value >= max ? "READY" : $"{Number(value)}/{max}";
        Paint(active, !active ? Off : full ? Gold : Edge, DarkBack, active ? (value ?? 0) / (double)max : 0, false);
    }

    /// <summary>Hvor tæt bunden er, fra 0 til 1. Kun bunden: logo, tal og kant ændres ikke.</summary>
    public static double Back { get; set; } = 1;
    private static readonly System.Collections.Generic.Dictionary<(Brush, double), Brush> Thin = [];
    private static Brush Thinner(Brush brush)
    {
        if (Back >= 1) return brush;
        if (Thin.TryGetValue((brush, Back), out var ready)) return ready;
        if (Thin.Count > 300) Thin.Clear();
        var made = brush.Clone(); made.Opacity = brush.Opacity * Back; made.Freeze(); return Thin[(brush, Back)] = made;
    }

    private void Paint(bool active, Brush edge, Brush back, double fraction, bool badge)
    {
        IsOn = active;
        BorderBrush = edge; Background = Thinner(back);
        _bar.Background = edge; _bar.Width = Math.Round(BarWidth * Math.Clamp(fraction, 0, 1)); // hele pixels, så der ikke tegnes om uden grund
        _icon.Opacity = active ? 1 : 0.22;
        _value.Opacity = _label.Opacity = active ? 1 : 0.5;
        Opacity = active ? 1 : 0.7;
        _badge.Visibility = badge ? Visibility.Visible : Visibility.Collapsed;
    }

    public static TextBlock Text(double size, FontWeight weight) => new()
    {
        FontSize = size, FontWeight = weight, FontFamily = Outlined.Bss, Foreground = Brushes.White,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
    };

    public static SolidColorBrush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
