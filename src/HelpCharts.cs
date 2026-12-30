using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace BssOverlay;

/// <summary>Hjælpebillederne: BSS Boost Overlays egne oversigter, bygget af tekst og billeder fra spillet.</summary>
internal static class HelpCharts
{
    private static readonly (string Treat, string Top, string Bottom, string[] Bees)[] Fruit =
    [
        ("Sunflower Seed", "#F4EEDC", "#D6CBA8", ["Basic", "Bomber", "Carpenter", "Commander", "Demo", "Ninja", "Looker", "Precise", "Vector"]),
        ("Strawberry", "#F27A7A", "#D24848", ["Baby", "Rad", "Rage", "Rascal", "Riley", "Shy", "Spicy", "Stubborn"]),
        ("Pineapple", "#FFF07A", "#EFC63A", ["Brave", "Demon", "Exhausted", "Fire", "Fuzzy", "Hasty", "Honey", "Lion", "Shocked"]),
        ("Blueberry", "#8CC4F6", "#4A8EDC", ["Bubble", "Bucko", "Bumble", "Buoyant", "Cool", "Diamond", "Frosty", "Music", "Tadpole"]),
    ];

    private static readonly (string Wax, string Title, string Color, string[] Items)[] Wax =
    [
        ("Caustic Wax", "Caustic Wax", "#4FBF5A", ["Bandage", "Camo Bandana", "Kazoo", "Smiley Sticker", "Whistle", "Charm Bracelet", "Paperclip", "Beret", "Bang Snap", "Bead Lizard", "Pink Shades", "Lei", "Demon Talisman", "Camphor Lip Balm", "Autumn Sunhat", "Rose Headband", "Pink Eraser", "Candy Ring", "Thimble", "Thumbtack"]),
        ("Soft Wax", "Usually not Caustic, but have abilities", "#E8C84A", ["Reindeer Antlers", "Festive Wreath"]),
        ("Hard Wax", "Hard Wax", "#F0784A", ["Sweatband", "Bottle Cap", "Elf Cap", "Single Mitten", "Warm Scarf", "Peppermint Antennas", "Beesmas Top", "Pinecone", "Icicles", "Beesmas Tree Hat", "Bubble Light", "Snow Tiara", "Snowglobe", "Toy Horn", "Paper Angel", "Toy Drum", "Lump of Coal", "Poinsettia", "Electric Candle"]),
    ];

    private static readonly (string Hive, string Color, string[] Order)[] Ornaments =
    [
        ("Red hive", "#E04A3A", ["Robo Bear", "Stick Bug", "Spirit Bear", "Black Bear", "Panda Bear", "Mother Bear"]),
        ("Blue hive", "#3A86E0", ["Bucko Bee", "Robo Bear", "Black Bear", "Science Bear", "Spirit Bear"]),
        ("White hive", "#C9D2DA", ["Robo Bear", "Stick Bug", "Spirit Bear", "Polar Bear", "Mother Bear"]),
    ];

    internal static readonly string[] Names = ["Fruit", "Wax", "Ornaments"];

    public static FrameworkElement Make(string name) => name switch { "Fruit" => FruitChart(), "Wax" => WaxChart(), _ => OrnamentChart() };

    private static TextBlock Text(string text, double size, string color = "#16222B") => new() { Text = text, FontSize = size, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Theme.Parse(color)), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
    private static Border Box(UIElement child, string top, string? bottom = null) => new() { Child = child, CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(2), Background = new LinearGradientBrush(Theme.Parse(top), Theme.Parse(bottom ?? top), 90) };

    private static FrameworkElement FruitChart()
    {
        var grid = new UniformGrid { Columns = 4 };
        foreach (var (treat, top, bottom, bees) in Fruit)
        {
            var list = new StackPanel(); var picture = ItemPicture.Of(treat, 50); picture.HorizontalAlignment = HorizontalAlignment.Center; list.Children.Add(picture);
            var title = Text(treat, 15); title.HorizontalAlignment = HorizontalAlignment.Center; title.Margin = new Thickness(0, 3, 0, 4); list.Children.Add(title);
            foreach (var b in bees)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) }; row.Children.Add(ItemPicture.Bee(b, 38));
                var name = Text(b, 14.5); name.Margin = new Thickness(7, 3, 0, 0); row.Children.Add(name); list.Children.Add(row);
            }
            grid.Children.Add(Box(list, top, bottom));
        }
        return grid;
    }

    private static WrapPanel Chips(string[] items, string color, bool numbers)
    {
        var wrap = new WrapPanel();
        for (int i = 0; i < items.Length; i++)
        {
            if (numbers && i > 0) { var arrow = Text("›", 19, "#FFFFFF"); arrow.Margin = new Thickness(3, 0, 3, 2); wrap.Children.Add(arrow); }
            wrap.Children.Add(new Border { Child = Text(numbers ? $"{i + 1}. {items[i]}" : items[i], 13.5), Background = new SolidColorBrush(Theme.Parse(color)), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 5, 8, 2), Margin = new Thickness(numbers ? 0 : 2, 2, numbers ? 0 : 2, 2) });
        }
        return wrap;
    }

    private static FrameworkElement WaxChart()
    {
        var all = new StackPanel();
        foreach (var (wax, title, color, items) in Wax)
        {
            var row = new StackPanel(); var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 0, 3) }; if (wax == title) head.Children.Add(ItemPicture.Of(wax, 32));
            var text = Text(title, 16, "#FFFFFF"); text.Margin = new Thickness(wax == title ? 7 : 0, 3, 0, 0); head.Children.Add(text); row.Children.Add(head); row.Children.Add(Chips(items, color, false)); all.Children.Add(Box(row, "#23262E", "#17191F"));
        }
        return all;
    }

    private static FrameworkElement OrnamentChart()
    {
        var all = new StackPanel();
        foreach (var (hive, color, order) in Ornaments)
        {
            var row = new StackPanel(); var text = Text(hive, 16, "#FFFFFF"); text.Margin = new Thickness(2, 2, 0, 3); row.Children.Add(text); row.Children.Add(Chips(order, color == "#E04A3A" ? "#FF8A7A" : color == "#3A86E0" ? "#7ABCFF" : "#E6ECF1", true)); all.Children.Add(Box(row, "#1F7A5C", "#125240"));
        }
        var note = Text("Who to give your Beesmas Presents to first. Honey Bee and Gummy Bear give their ornaments for finishing their quests, so start those early. Red hive: get Riley Bee's as soon as you can too.", 13.5, "#FFFFFF"); all.Children.Add(Box(note, "#17191F"));
        return all;
    }
}
