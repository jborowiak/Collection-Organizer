using OpenCvSharp;

namespace SugarBags.Vision;

/// <summary>
/// Stage 0 normalization (architecture §2.2): upright orientation, long side of at most
/// <see cref="MaxSide"/> pixels and mild local contrast normalization (CLAHE).
/// </summary>
public sealed class ImageNormalizer
{
    public const int MaxSide = 1024;

    private const double ClaheClipLimit = 1.5;
    private const int ClaheTiles = 8;

    /// <summary>Decodes an image file (JPEG, PNG, ...) and normalizes it. The caller owns the result.</summary>
    /// <exception cref="ArgumentException">The data is not a readable image.</exception>
    public Mat Normalize(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.Length == 0)
        {
            throw new ArgumentException("The data is not a readable image.", nameof(file));
        }

        // OpenCV's own EXIF handling is switched off so that orientation is applied exactly once.
        using var decoded = Cv2.ImDecode(file, ImreadModes.Color | ImreadModes.IgnoreOrientation);
        if (decoded.Empty())
        {
            throw new ArgumentException("The data is not a readable image.", nameof(file));
        }

        using var upright = ExifOrientation.Apply(decoded, ExifOrientation.Read(file));
        using var resized = LimitSize(upright);
        return EqualizeContrast(resized);
    }

    private static Mat LimitSize(Mat image)
    {
        var longSide = Math.Max(image.Width, image.Height);
        if (longSide <= MaxSide)
        {
            return image.Clone();
        }

        var scale = (double)MaxSide / longSide;
        var size = new Size(
            Math.Max(1, (int)Math.Round(image.Width * scale)),
            Math.Max(1, (int)Math.Round(image.Height * scale)));
        var result = new Mat();
        Cv2.Resize(image, result, size, interpolation: InterpolationFlags.Area);
        return result;
    }

    /// <summary>CLAHE on the lightness channel only, so that colours are preserved.</summary>
    private static Mat EqualizeContrast(Mat image)
    {
        using var lab = new Mat();
        Cv2.CvtColor(image, lab, ColorConversionCodes.BGR2Lab);

        using var lightness = new Mat();
        Cv2.ExtractChannel(lab, lightness, 0);
        using var clahe = Cv2.CreateCLAHE(ClaheClipLimit, new Size(ClaheTiles, ClaheTiles));
        using var equalized = new Mat();
        clahe.Apply(lightness, equalized);
        Cv2.InsertChannel(equalized, lab, 0);

        var result = new Mat();
        Cv2.CvtColor(lab, result, ColorConversionCodes.Lab2BGR);
        return result;
    }
}
