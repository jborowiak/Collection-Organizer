using OpenCvSharp;

namespace SugarBags.Vision;

/// <summary>A rotated copy of a bag image. Dispose to release the pixels.</summary>
/// <param name="Degrees">Clockwise rotation: 0, 90, 180 or 270.</param>
public sealed record RotationVariant(int Degrees, Mat Image) : IDisposable
{
    public void Dispose() => Image.Dispose();
}

/// <summary>
/// A bag may be photographed upside down, so 0° and 180° are always produced, plus 90° and 270°
/// for roughly square bags (architecture §2.2 Stage 0).
/// </summary>
public static class RotationVariants
{
    /// <summary>Long side divided by short side below which a bag counts as roughly square.</summary>
    public const double SquareAspectRatio = 1.2;

    /// <summary>The caller disposes every returned variant.</summary>
    public static IReadOnlyList<RotationVariant> Create(Mat image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (image.Empty())
        {
            throw new ArgumentException("The image is empty.", nameof(image));
        }

        var aspect = (double)Math.Max(image.Width, image.Height) / Math.Min(image.Width, image.Height);
        var variants = new List<RotationVariant>
        {
            new(0, image.Clone()),
            Rotate(image, 180, RotateFlags.Rotate180),
        };

        if (aspect < SquareAspectRatio)
        {
            variants.Add(Rotate(image, 90, RotateFlags.Rotate90Clockwise));
            variants.Add(Rotate(image, 270, RotateFlags.Rotate90Counterclockwise));
        }

        return variants;
    }

    private static RotationVariant Rotate(Mat image, int degrees, RotateFlags flags)
    {
        var rotated = new Mat();
        Cv2.Rotate(image, rotated, flags);
        return new RotationVariant(degrees, rotated);
    }
}
