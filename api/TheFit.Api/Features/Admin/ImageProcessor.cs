using SkiaSharp;

namespace TheFit.Api.Features.Admin;

public sealed record StoredImage(string Url, int Width, int Height);

/// <summary>
/// Re-encodes every upload: proves it's a real image, fixes phone rotation, caps the long edge,
/// strips metadata (GPS, camera) and saves as WebP under a random name. Originals are never kept.
/// </summary>
public static class ImageProcessor
{
    public const long MaxBytes = 15 * 1024 * 1024;
    private const int MaxEdge = 1920;
    private const long MaxPixels = 60_000_000;

    public static StoredImage Save(Stream input, string mediaRoot, string urlPrefix = "/media")
    {
        using var codec = SKCodec.Create(input) ?? throw new InvalidDataException("not-an-image");
        if ((long)codec.Info.Width * codec.Info.Height > MaxPixels) throw new InvalidDataException("too-large");

        using var decoded = SKBitmap.Decode(codec) ?? throw new InvalidDataException("not-an-image");
        using var oriented = Orient(decoded, codec.EncodedOrigin);

        var scale = Math.Min(1.0, (double)MaxEdge / Math.Max(oriented.Width, oriented.Height));
        var width = Math.Max(1, (int)Math.Round(oriented.Width * scale));
        var height = Math.Max(1, (int)Math.Round(oriented.Height * scale));
        using var resized = scale < 1
            ? oriented.Resize(new SKImageInfo(width, height), new SKSamplingOptions(SKCubicResampler.Mitchell))
            : oriented.Copy();

        using var image = SKImage.FromBitmap(resized);
        using var data = image.Encode(SKEncodedImageFormat.Webp, 80);

        Directory.CreateDirectory(mediaRoot);
        var name = $"{Guid.NewGuid():N}.webp";
        using (var file = File.Create(Path.Combine(mediaRoot, name))) data.SaveTo(file);

        return new StoredImage($"{urlPrefix}/{name}", width, height);
    }

    /// <summary>Applies the EXIF rotation phones write instead of rotating pixels.</summary>
    private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        var (degrees, swap) = origin switch
        {
            SKEncodedOrigin.RightTop => (90, true),
            SKEncodedOrigin.BottomRight => (180, false),
            SKEncodedOrigin.LeftBottom => (270, true),
            _ => (0, false),
        };
        if (degrees == 0) return source.Copy();

        var rotated = new SKBitmap(swap ? source.Height : source.Width, swap ? source.Width : source.Height);
        using var canvas = new SKCanvas(rotated);
        canvas.Translate(rotated.Width / 2f, rotated.Height / 2f);
        canvas.RotateDegrees(degrees);
        canvas.Translate(-source.Width / 2f, -source.Height / 2f);
        canvas.DrawBitmap(source, 0, 0);
        return rotated;
    }
}
