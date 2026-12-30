using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace BssOverlay;

/// <summary>Billederne af waxes og ting. De ligger i programmet, så der aldrig hentes noget fra nettet.</summary>
public static class ItemPicture
{
    private static readonly Dictionary<string, BitmapSource?> Known = new(StringComparer.Ordinal);

    public static BitmapSource? Find(string name) => Load("item_" + name);

    private static BitmapSource? Load(string id)
    {
        if (Known.TryGetValue(id, out var had)) return had;
        BitmapImage? image = null; using (var data = typeof(ItemPicture).Assembly.GetManifestResourceStream(id))
            if (data is not null) { image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.StreamSource = data; image.EndInit(); image.Freeze(); }
        if (Known.Count > 500) Known.Clear();
        return Known[id] = image;
    }

    /// <summary>En af bierne fra spillet.</summary>
    public static FrameworkElement Bee(string name, double size)
    {
        var image = new Image { Source = Load("bee_" + name.ToLowerInvariant()), Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality); return image;
    }

    /// <summary>Billedet alene. Har tingen intet billede, vises en prik, så rækkerne stadig passer sammen.</summary>
    public static FrameworkElement Of(string name, double size)
    {
        if (Find(name) is not { } picture) return new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center, Children = { LootWindow.Dot(name, size * 0.55) } };
        var image = new Image { Source = picture, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality); return image;
    }

    private static readonly Brush Honey = Fill(), Edge = Tile.Frozen(0x8A, 0x4B, 0x08);
    private static Brush Fill() { var b = new LinearGradientBrush(Color.FromRgb(0xFF, 0xDD, 0x62), Color.FromRgb(0xF2, 0xA0, 0x1E), 90); b.Freeze(); return b; }

    /// <summary>Billedet i en celle fra en bikage.</summary>
    public static FrameworkElement Comb(string name, double size)
    {
        double w = size, h = size, side = h / 4; var cell = new Polygon { Fill = Honey, Stroke = Edge, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
        foreach (var (x, y) in new[] { (w / 2, 1), (w - 2, side), (w - 2, h - side), (w / 2, h - 1), (2, h - side), (2, side) }) cell.Points.Add(new Point(x, y));
        var picture = Of(name, size * 0.68); picture.HorizontalAlignment = HorizontalAlignment.Center;
        return new Grid { Width = w, Height = h, VerticalAlignment = VerticalAlignment.Center, Children = { cell, picture } };
    }
}
