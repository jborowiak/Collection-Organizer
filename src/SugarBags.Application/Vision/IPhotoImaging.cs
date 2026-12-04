namespace SugarBags.Application.Vision;

/// <param name="Degrees">Clockwise rotation: 0, 90, 180 or 270.</param>
public sealed record RotatedImage(int Degrees, ImageData Image);

/// <summary>The plain image operations that indexing needs.</summary>
public interface IPhotoImaging
{
    /// <summary>The rotations under which a bag is stored (architecture §2.2 Stage 0).</summary>
    IReadOnlyList<RotatedImage> Rotations(ImageData bag);

    /// <summary>A copy turned 90° counterclockwise.</summary>
    ImageData TurnCounterclockwise(ImageData image);

    /// <param name="quality">1..100.</param>
    /// <param name="maxSide">Shrinks the image until its long side fits; never enlarges.</param>
    byte[] EncodeJpeg(ImageData image, int quality, int? maxSide = null);

    /// <summary>
    /// A 64-bit fingerprint that stays almost the same when an image is resized or recompressed:
    /// few differing bits mean practically the same picture.
    /// </summary>
    long PerceptualHash(ImageData image);
}
