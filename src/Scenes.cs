using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BssOverlay;

/// <summary>Et roligt billede til hvert tema. Bunden tegnes af programmet; bierne og tingene er billeder fra Bee Swarm Simulator.</summary>
/// <summary>De to temaer med ensfarvet baggrund.</summary>
public static class Plain { public const string Black = "plainblack", White = "plainwhite"; }

public static class Scenes
{
    private const double W = 820, H = 660;
    private static (string Id, ImageSource Picture)? _last;
    private static readonly Dictionary<string, ImageSource> Small = [];

    /// <summary>Kun det seneste huskes, for hvert fylder ca. 9 MB.</summary>
    public static ImageSource For(string id)
    {
        string key = id == Theme.OwnId ? id + Theme.Own.Board + Theme.OwnKey : id;
        if (_last is not { } l || l.Id != key) _last = l = (key, Render(id, 2));
        return l.Picture;
    }

    /// <summary>Lille udgave til listen over temaer.</summary>
    public static ImageSource Thumb(string id) => id == Theme.OwnId ? Render(id, 0.16) : Small.TryGetValue(id, out var s) ? s : Small[id] = Render(id, 0.16);

    private static ImageSource Render(string id, double scale)
    {
        var drawing = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(drawing, BitmapScalingMode.HighQuality); using (var dc = drawing.RenderOpen()) { dc.PushClip(new RectangleGeometry(new Rect(0, 0, W, H))); new Painter(dc).Paint(id); }
        var picture = new RenderTargetBitmap((int)(W * scale), (int)(H * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32); picture.Render(drawing); picture.Freeze();
        return picture;
    }

    private sealed class Painter(DrawingContext dc)
    {
        private readonly Random _rnd = new(7); // altid det samme billede
        private double R(double a, double b) => a + _rnd.NextDouble() * (b - a);

        private static Color C(string hex, double a = 1) { var c = Theme.Parse(hex); c.A = (byte)Math.Round(a * 255); return c; }
        private static SolidColorBrush B(string hex, double a = 1) => new(C(hex, a));
        private static Pen P(string hex, double a, double thick) => new(B(hex, a), thick) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

        private void Sky(params string[] colors)
        {
            var stops = new GradientStopCollection(colors.Select((c, i) => new GradientStop(C(c), i / (double)Math.Max(1, colors.Length - 1))));
            dc.DrawRectangle(new LinearGradientBrush(stops, 90), null, new Rect(0, 0, W, H));
        }
        private void Glow(double x, double y, double r, string hex, double a) => dc.DrawEllipse(new RadialGradientBrush(C(hex, a), C(hex, 0)), null, new Point(x, y), r, r);
        private void Dot(double x, double y, double r, Brush? fill, Pen? line = null) => dc.DrawEllipse(fill, line, new Point(x, y), r, r);

        private void Shape(IReadOnlyList<Point> points, Brush? fill, Pen? line = null, bool closed = true)
        {
            var shape = new StreamGeometry(); using (var g = shape.Open()) { g.BeginFigure(points[0], fill is not null, closed); g.PolyLineTo([.. points.Skip(1)], line is not null, true); }
            dc.DrawGeometry(fill, line, shape);
        }

        private void Star(double x, double y, double r, double turn, Brush? fill, Pen? line, double inner = 0.5, int tips = 5) => Shape([.. Enumerable.Range(0, tips * 2).Select(i =>
        {
            double a = (i * 180.0 / tips - 90 + turn) * Math.PI / 180, d = i % 2 == 0 ? r : r * inner; return new Point(x + d * Math.Cos(a), y + d * Math.Sin(a));
        })], fill, line);

        private void Hex(double x, double y, double r, Brush? fill, Pen? line) => Shape([.. Enumerable.Range(0, 6).Select(i => new Point(x + r * Math.Cos(Math.PI / 3 * i + Math.PI / 6), y + r * Math.Sin(Math.PI / 3 * i + Math.PI / 6)))], fill, line);

        /// <summary>Bikage. Cellerne lyser mest tæt på de punkter, der er givet.</summary>
        private void Comb(double r, string fill, string line, double low, double high, params (double X, double Y, double Reach)[] lights)
        {
            double wide = r * Math.Sqrt(3);
            for (int row = -1; row * r * 1.5 < H + r; row++)
                for (int col = -1; col * wide < W + wide; col++)
                {
                    double x = col * wide + (row % 2 == 0 ? 0 : wide / 2), y = row * r * 1.5, near = lights.Max(l => Math.Clamp(1 - Math.Sqrt((x - l.X) * (x - l.X) + (y - l.Y) * (y - l.Y)) / l.Reach, 0, 1));
                    double a = low + (high - low) * near * R(0.45, 1);
                    Hex(x, y, r - 2.5, B(fill, a), P(line, Math.Min(1, low * 1.6 + near * 0.6), 1.5));
                    if (high > 0.2 && near > 0.35 && R(0, 1) > 0.45) Shape([new(x - r * 0.5, y - r * 0.18), new(x - r * 0.5, y - r * 0.36), new(x - r * 0.08, y - r * 0.6)], null, P("#FFFFFF", near * 0.45, 2.4), false);
                }
        }

        /// <summary>Noget tykt, der løber ned fra toppen.</summary>
        private void Drips(string top, string bottom, double from, double to, double width, string shine)
        {
            var shape = new StreamGeometry(); var ends = new List<(double X, double Y, double W)>(); double lip = from + width * 0.4;
            using (var g = shape.Open())
            {
                g.BeginFigure(new Point(-40, -10), true, true); g.LineTo(new Point(-40, lip), false, false); double x = -40;
                while (x < W + 40)
                {
                    double w = width * R(0.7, 1.2), gap = width * R(0.5, 1.1), end = Math.Max(lip + 4, from + (to - from) * Math.Pow(R(0, 1), 1.6));
                    g.LineTo(new Point(x, end), false, true); g.ArcTo(new Point(x + w, end), new Size(w / 2, w / 2), 0, false, SweepDirection.Counterclockwise, false, true);
                    g.LineTo(new Point(x + w, lip), false, true); g.ArcTo(new Point(x + w + gap, lip), new Size(gap / 2, gap / 2), 0, false, SweepDirection.Clockwise, false, true);
                    ends.Add((x, end, w)); x += w + gap;
                }
                g.LineTo(new Point(x, -10), false, false);
            }
            dc.DrawGeometry(new LinearGradientBrush(C(top), C(bottom), 90), null, shape);
            foreach (var (x, y, w) in ends) dc.DrawRoundedRectangle(B(shine, 0.6), null, new Rect(x + w * 0.2, Math.Max(8, y - w * 1.1), w * 0.14, w * 0.9), w * 0.07, w * 0.07);
        }

        /// <summary>Bakker eller bølger, der fylder ned til bunden.</summary>
        private void Hills(double y, double height, double length, double shift, Brush fill, Pen? edge = null)
        {
            var top = new List<Point>(); for (double x = -10; x <= W + 10; x += 6) top.Add(new(x, y + Math.Sin(x / length + shift) * height + Math.Sin(x / length * 2.3 + shift * 1.7) * height * 0.35));
            Shape([new(-10, H + 10), .. top, new(W + 10, H + 10)], fill); if (edge is not null) Shape(top, null, edge, false);
        }

        private void Bubbles(int count, double most, string line)
        {
            for (int i = 0; i < count; i++)
            {
                double r = 4 + Math.Pow(R(0, 1), 2.4) * most, x = R(0, W), y = R(0, H); Dot(x, y, r, B(line, 0.12), P(line, 0.6, Math.Max(1.2, r / 13)));
                dc.DrawEllipse(B("#FFFFFF", 0.75), null, new Point(x - r * 0.36, y - r * 0.38), r * 0.17, r * 0.12);
            }
        }

        private void Sparks(int count, string hex, double most, double top = 0, double bottom = H)
        {
            for (int i = 0; i < count; i++) { double x = R(0, W), y = R(top, bottom), r = R(0.8, most); if (r > most * 0.6) Glow(x, y, r * 5, hex, 0.35); Dot(x, y, r, B(hex, R(0.5, 1))); }
        }

        private void Turned(double x, double y, double angle, Action draw) { dc.PushTransform(new TranslateTransform(x, y)); dc.PushTransform(new RotateTransform(angle)); draw(); dc.Pop(); dc.Pop(); }

        private void Petal(double x, double y, double size, double angle, string hex, double a) => Turned(x, y, angle, () =>
            dc.DrawGeometry(B(hex, a), null, Geometry.Parse(FormattableString.Invariant($"M0,0 C{size * 0.6},{-size * 0.3} {size * 0.5},{-size * 0.9} {size * 0.12},{-size} L0,{-size * 0.84} L{-size * 0.12},{-size} C{-size * 0.5},{-size * 0.9} {-size * 0.6},{-size * 0.3} 0,0Z"))));

        private void Cloud(double x, double y, double s)
        {
            foreach (var (dx, dy, r) in new[] { (-50.0, 6.0, 26.0), (-22, -12, 34), (16, -20, 42), (50, 2, 30), (0, 10, 34) }) Dot(x + dx * s, y + (dy + 5) * s, r * s, B("#A9CDEB"));
            foreach (var (dx, dy, r) in new[] { (-50.0, 6.0, 25.0), (-22, -12, 33), (16, -20, 41), (50, 2, 29), (0, 8, 33) }) Dot(x + dx * s, y + dy * s, r * s, B("#FFFFFF"));
        }

        private static Brush Shade(string a, string b, double t)
        {
            Color x = Theme.Parse(a), y = Theme.Parse(b); t = Math.Clamp(t, 0, 1); return new SolidColorBrush(Color.FromRgb((byte)(x.R + (y.R - x.R) * t), (byte)(x.G + (y.G - x.G) * t), (byte)(x.B + (y.B - x.B) * t)));
        }
        private static string ItemMix(string a, string b, double t) => ((SolidColorBrush)Shade(a, b, t)).Color.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Demon, Diamond og Gummy Mask i BSS Boost Overlays egen streg. Den, der passer til hiven, er øverst.</summary>
        private void Masks(bool blue)
        {
            dc.DrawRectangle(new LinearGradientBrush(C(blue ? "#8FD8FA" : "#F4675F"), C(blue ? "#5AA8E6" : "#C93238"), 90), null, new Rect(0, 0, W, H));
            Shape([new(-5, 105), new(392, 372), new(400, 670), new(-5, 670)], B(blue ? "#E5524E" : "#8FD2F7"), P("#FFFFFF", 0.9, 5)); Shape([new(825, 100), new(392, 372), new(400, 670), new(825, 670)], B("#DE7EF0"), P("#FFFFFF", 0.9, 5));
            Comb(38, "#FFFFFF", "#FFFFFF", 0.03, 0.12, (410, 330, 500)); Mask(blue ? 1 : 0, 400, 205, 1.5); Mask(blue ? 0 : 1, 205, 535, 1.2); Mask(2, 610, 520, 1.35);
        }

        private void Mask(int kind, double x, double y, double s)
        {
            dc.PushTransform(new TranslateTransform(x, y)); dc.PushTransform(new ScaleTransform(s, s)); var edge = P("#1D1B22", 1, 5);
            void G(string path, string top, string bottom, Pen? line) => dc.DrawGeometry(new LinearGradientBrush(C(top), C(bottom), 90), line, Geometry.Parse(path));
            var (hat, hatEnd, face, faceEnd, band, sign) = kind switch { 0 => ("#4A3A40", "#1E1518", "#3A2C31", "#191114", "#B3161C", "#FF4A3A"), 1 => ("#C9F4FF", "#6FC4E8", "#B4EBFF", "#63BCE6", "#FFFFFF", "#FFFFFF"), _ => ("#F08AF0", "#B04FC8", "#EB94F2", "#A848C4", "#2AF0A0", "#1FD48C") };
            if (kind == 0) foreach (int side in new[] { -1, 1 }) { dc.PushTransform(new ScaleTransform(side, 1)); G("M34,-22 C62,-34 74,-62 78,-96 C98,-66 90,-24 54,2Z", "#E8352C", "#7A0C12", edge); dc.Pop(); }
            G("M-46,4 L46,4 L44,58 C40,72 -40,72 -44,58Z", face, faceEnd, edge); G("M-46,2 C-46,-62 46,-62 46,2Z", hat, hatEnd, edge); G("M-62,0 L62,0 L58,14 L-58,14Z", band, ItemMix(band, "#000000", 0.25), edge);
            if (kind == 1) { G("M-44,-8 L-36,-52 L-20,-28 L0,-74 L20,-28 L36,-52 L44,-8Z", "#FFFFFF", "#CFEFFC", edge); foreach (var (dx, dy) in new[] { (-36.0, -54.0), (0, -76), (36, -54) }) Dot(dx, dy, 6, B("#7FE4FF"), P("#1D1B22", 1, 3)); }
            if (kind == 2) G("M-15,-44 L15,-44 L13,-66 C8,-72 -8,-72 -13,-66Z", "#4DFFB8", "#1BB87A", edge);
            if (kind == 0) { Shape([new(-30, 22), new(-10, 31), new(-13, 39), new(-26, 36)], B(sign)); Shape([new(30, 22), new(10, 31), new(13, 39), new(26, 36)], B(sign)); Shape([new(-24, 50), new(-14, 57), new(-6, 48), new(0, 58), new(6, 48), new(14, 57), new(24, 50)], null, P(sign, 1, 5), false); }
            else if (kind == 1) { Star(-18, 32, 12, 0, B(sign), P("#3F9CC8", 1, 2), 0.42, 4); Star(18, 32, 12, 0, B(sign), P("#3F9CC8", 1, 2), 0.42, 4); G("M-14,48 C-6,60 6,60 14,48Z", "#FFFFFF", "#FFFFFF", P("#3F9CC8", 1, 2)); }
            else { dc.DrawEllipse(B(sign), null, new Point(-18, 32), 6, 10); dc.DrawEllipse(B(sign), null, new Point(18, 32), 6, 10); dc.DrawGeometry(null, P(sign, 1, 6), Geometry.Parse("M-18,49 C-8,60 8,60 18,49")); }
            dc.Pop(); dc.Pop();
        }

        /// <summary>Et rigtigt billede fra Bee Swarm Simulator (af Onett). w er bredden.</summary>
        private void Pic(string name, double x, double y, double w, double angle = 0, bool mirror = false)
        {
            using var data = typeof(Scenes).Assembly.GetManifestResourceStream("scene_" + name); if (data is null) return;
            var image = new BitmapImage(); image.BeginInit(); image.StreamSource = data; image.CacheOption = BitmapCacheOption.OnLoad; image.EndInit(); image.Freeze();
            double h = w * image.PixelHeight / image.PixelWidth; Turned(x, y, angle, () => { dc.PushTransform(new ScaleTransform(mirror ? -1 : 1, 1)); dc.DrawImage(image, new Rect(-w / 2, -h / 2, w, h)); dc.Pop(); });
        }

        /// <summary>Nyt tal, hver gang BSS Boost Overlay åbnes, så tingene ikke altid ligger det samme sted.</summary>
        private static readonly int Today = Random.Shared.Next(1_000_000);

        /// <summary>Kun fire små ting. De får tilfældige pladser, men altid et sted, hvor menuen har et hul, så de er en detalje og ikke fylder.</summary>
        private void Bees(string id, params string[] names)
        {
            int seed = Today; foreach (char c in id) seed = unchecked(seed * 31 + c); var random = new Random(seed);
            double Any(double a, double b) => a + random.NextDouble() * (b - a);
            var places = new List<(double X, double Y)> { (Any(250, 410), 23), (Any(500, 690), 23), (Any(555, 635), 343), (Any(700, 775), 343), (Any(45, 150), Any(602, 620)) };
            foreach (string name in names)
            {
                var (x, y) = places[random.Next(places.Count)]; places.Remove((x, y)); bool bee = char.IsLower(name[0]);
                Pic(name, x, y, bee ? 64 : 40, Any(-12, 12), bee && random.Next(2) == 0);
            }
        }

        private void Things(string id)
        {
            switch (id)
            {
                case "black": Bees(id, "basic", "honey", "Royal Jelly", "Treat"); break;
                case "popstar": Bees(id, "bubble", "buoyant", "Blueberry", "Star Jelly"); break;
                case "red": Bees(id, "rage", "spicy", "Strawberry", "Red Extract"); break;
                case "blue": Bees(id, "bumble", "cool", "Blueberry", "Blue Extract"); break;
                case "gummy": Bees(id, "gummy", "gummy", "Gumdrop", "Glue"); break;
                case "honey": Bees(id, "honey", "basic", "Honeysuckle", "Treat"); break;
                case "precision": Bees(id, "precise", "vector", "Purple Potion", "Stinger"); break;
                case "focus": Bees(id, "looker", "commander", "Magic Bean", "Sunflower Seed"); break;
                case "dark": Bees(id, "ninja", "digital", "Robo Pass", "White Drive"); break;
                case "light": Bees(id, "hasty", "basic", "Pineapple", "Strawberry"); break;
                case "sakura": Bees(id, "baby", "baby", "Spirit Petal", "Satisfying Vial"); break;
                case "sunset": Bees(id, "lion", "lion", "Tropical Drink", "Coconut"); break;
                case "mint": Bees(id, "tadpole", "tadpole", "Neonberry", "Enzyme"); break;
                case "ocean": Bees(id, "bubble", "diamond", "Star Jelly", "Diamond Egg"); break;
                case "royal": Bees(id, "diamond", "commander", "Gold Egg", "Mythic Egg"); break;
                case "midnight": Bees(id, "music", "ninja", "Moon Charm", "Night Bell"); break;
                case "lava": Bees(id, "fire", "demon", "Hard Wax", "Red Extract"); break;
                case "neon": Bees(id, "photon", "digital", "Glitched Drive", "Blue Drive"); break;
                case Theme.OwnId: Bees(id, "basic", "basic", "Treat", "Royal Jelly"); break;
            }
        }

        public void Paint(string id) { Back(id); Things(id); }

        private void Back(string id)
        {
            switch (id)
            {
                case Plain.Black: Sky("#0A0A0C"); break;
                case Plain.White: Sky("#F7F8FA"); break;
                case "popstar": Calm("#1450A8", "#0A2C6E", "#061538", "#5AD4FF"); Bubbles(9, 20, "#9BEEFF"); break;
                case "red": Calm("#E8502A", "#C2281C", "#6A0F14", "#FFC98A"); break;
                case "blue": Calm("#6CC0F8", "#3585DC", "#1A4C9C", "#EAF8FF"); break;
                case "gummy": Calm("#F595E4", "#C462E4", "#7A3CC4", "#FFE0FA"); Drips("#FF7AE0", "#E056CC", 10, 46, 40, "#FFFFFF"); break;
                case "honey": Calm("#FFDC70", "#FFBE34", "#DE8E14", "#FFF6CC"); Drips("#F09A0A", "#FFB01E", 10, 54, 44, "#FFF9DC"); break;
                case "precision": Calm("#7C44DC", "#4C1FA8", "#22104F", "#D8B8FF"); break;
                case "focus": Calm("#A2E078", "#4DB862", "#176A3C", "#F2FFC4"); break;
                case "dark": Calm("#2B323B", "#1B2026", "#101317", "#8FA2B6"); break;
                case "light": Sky("#6CBDF5", "#B4E1FB", "#EAF8FF"); Cloud(640, 120, 0.9); Cloud(330, 250, 0.7); Cloud(90, 420, 0.7); Hills(606, 14, 130, 0.6, B("#7CCB60")); break;
                case "sakura": Calm("#FFC6DD", "#FFDCE8", "#F5A3C2", "#FFFFFF"); for (int i = 0; i < 16; i++) Petal(R(0, W), R(0, H), R(9, 16), R(0, 360), "#FF8FBA", 0.7); break;
                case "sunset": Sky("#54308C", "#D2507E", "#FF9E50", "#FFD070"); Glow(620, 470, 330, "#FFF0A0", 0.7); Dot(620, 470, 74, B("#FFE9A0", 0.8)); Hills(590, 18, 130, 1, B("#5A1F5A")); break;
                case "mint": Calm("#C4F8E8", "#74DCC4", "#2C9C8A", "#FFFFFF"); break;
                case "ocean": Sky("#5FD4EC", "#1F90C4", "#0A4678"); Glow(620, -30, 430, "#F0FFFF", 0.6); Bubbles(12, 16, "#E4FDFF"); Hills(622, 10, 110, 3, B("#E0C98C")); break;
                case "royal": Calm("#2F4CB8", "#1D2F80", "#0E1748", "#FFD76A"); break;
                case "midnight": Sky("#0B1040", "#262A78", "#54459C"); Glow(700, 150, 190, "#E6E9FF", 0.45); Dot(700, 150, 42, B("#F3F0DA")); Sparks(46, "#FFFFFF", 1.9); break;
                case "lava": Calm("#5A1E12", "#38110C", "#1C0906", "#FF8A3A"); break;
                case "neon": Calm("#1C0B42", "#3C1070", "#120628", "#FF4FD0"); break;
                case Theme.OwnId: { var p = Theme.Own; Calm(ItemMix(p.Board, "#FFFFFF", 0.14), p.Board, ItemMix(p.Board, "#000000", Theme.Bright(p) ? 0.08 : 0.42), Theme.OwnKey); break; }
                case "masks": case "masks_blue": Masks(id == "masks_blue"); break;
                default: Calm("#1C1812", "#121113", "#0C0C0E", "#FFB51C"); Drips("#D98A0A", "#F0AC2A", 6, 44, 34, "#FFF6D0"); break;
            }
        }

        /// <summary>Rolig bund: tre farver, lidt lys øverst til højre og en svag bikage.</summary>
        private void Calm(string top, string middle, string bottom, string light) { Sky(top, middle, bottom); Glow(720, 60, 430, light, 0.24); Comb(40, light, light, 0.015, 0.13, (740, 60, 520), (220, 650, 330)); }
    }
}
