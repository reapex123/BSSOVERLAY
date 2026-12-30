using System;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BssOverlay;

/// <summary>Brugerens egne baggrunde til menuen. Billedet kopieres i passende størrelse, så originalen gerne må flyttes eller slettes.</summary>
public static class Backgrounds
{
    /// <summary>Test bruger sin egen mappe.</summary>
    internal static string? TestFolder;
    private static string Folder => TestFolder ?? Path.Combine(Path.GetDirectoryName(Settings.FilePath)!, "backgrounds");
    private const double Wide = 1640, High = 1240; // dobbelt af menuen, så det også er skarpt på skærme med høj opløsning

    /// <summary>Navnet for de tre masker, som følger med.</summary>
    public const string Masks = "masks";
    public const string Scene = "scene:";
    /// <summary>Følger den med programmet? Så er navnet nok, også i en profil fra en anden.</summary>
    public static bool Ready(string? name) => name == Masks || name is not null && name.StartsWith(Scene, StringComparison.Ordinal) && System.Linq.Enumerable.Any(Theme.All, t => t.Id == name[Scene.Length..]);

    /// <summary>Det, der skal ses bag menuen.</summary>
    public static ImageSource Pick(string? name, bool blue) => name == Masks ? Scenes.For(blue ? "masks_blue" : "masks") : Ready(name) ? Scenes.For(name![Scene.Length..]) : Open(name) ?? Standard;

    /// <summary>Den, der hører til temaet, når man ikke selv har valgt en.</summary>
    public static ImageSource Standard => Scenes.For(Theme.Current.Id);

    /// <summary>Kopierer billedet ind og giver navnet på kopien, eller null, hvis det ikke kan åbnes.</summary>
    public static string? Import(string path)
    {
        try
        {
            BitmapFrame frame;
            using (var file = File.OpenRead(path))
            {
                // Filen kan komme fra en anden. Et kæmpe billede kunne fylde hele hukommelsen, så målene tjekkes først.
                var head = BitmapDecoder.Create(file, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
                if ((long)head.PixelWidth * head.PixelHeight > 120_000_000) return null;
                file.Position = 0;
                frame = BitmapDecoder.Create(file, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0];
            }
            int turn = Turn(frame);
            double w = frame.PixelWidth, h = frame.PixelHeight, tw = turn % 180 == 0 ? w : h, th = turn % 180 == 0 ? h : w;
            double k = Math.Min(1, Math.Max(Wide / tw, High / th));
            int outW = Math.Max(1, (int)Math.Round(tw * k)), outH = Math.Max(1, (int)Math.Round(th * k));
            // Et meget langt billede skæres til i midten, så det ikke fylder for meget.
            int cutW = Math.Min(outW, (int)Wide * 2), cutH = Math.Min(outH, (int)High * 2);

            var drawing = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(drawing, BitmapScalingMode.HighQuality);
            using (var dc = drawing.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Theme.Parse("#A2DAF7")), null, new Rect(0, 0, cutW, cutH)); // bag gennemsigtige billeder
                dc.PushTransform(new TranslateTransform(cutW / 2.0, cutH / 2.0));
                dc.PushTransform(new RotateTransform(turn));
                dc.DrawImage(frame, new Rect(-w * k / 2, -h * k / 2, w * k, h * k));
            }
            var picture = new RenderTargetBitmap(cutW, cutH, 96, 96, PixelFormats.Pbgra32);
            picture.Render(drawing);
            var jpeg = new JpegBitmapEncoder { QualityLevel = 92 };
            jpeg.Frames.Add(BitmapFrame.Create(picture));
            using var memory = new MemoryStream();
            jpeg.Save(memory);
            var bytes = memory.ToArray();
            string name = "bg_" + Convert.ToHexString(SHA256.HashData(bytes))[..12].ToLowerInvariant() + ".jpg";
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name), bytes);
            return name;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or InvalidOperationException or OverflowException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }

    /// <summary>Den valgte baggrund som bytes, så den kan følge med en profil.</summary>
    public static byte[]? Bytes(string? name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        try { return File.ReadAllBytes(Path.Combine(Folder, Path.GetFileName(name))); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }

    /// <summary>Et billede fra en telefon kan være gemt på siden med en besked om at dreje det.</summary>
    private static int Turn(BitmapFrame frame)
    {
        try
        {
            return frame.Metadata is BitmapMetadata m && m.GetQuery("System.Photo.Orientation") is ushort o ? o switch { 3 => 180, 6 => 90, 8 => 270, _ => 0 } : 0;
        }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException or ArgumentException or IOException) { return 0; }
    }

    /// <summary>Den valgte baggrund, eller null, hvis der ikke er en, eller den er væk.</summary>
    public static BitmapImage? Open(string? name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        try
        {
            using var file = File.OpenRead(Path.Combine(Folder, Path.GetFileName(name)));
            var image = new BitmapImage();
            image.BeginInit(); image.StreamSource = file; image.CacheOption = BitmapCacheOption.OnLoad; image.EndInit(); image.Freeze();
            return image;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or InvalidOperationException) { return null; }
    }
}
