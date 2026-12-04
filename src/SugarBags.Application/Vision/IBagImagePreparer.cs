namespace SugarBags.Application.Vision;

/// <summary>
/// A point as shares (0..1) of the width and height of the upright photo, so that it does not
/// depend on the size at which the photo was shown or processed.
/// </summary>
public readonly record struct ImagePoint(double X, double Y);

/// <param name="Bag">The flattened bag, or the whole photo when no corners are known.</param>
/// <param name="Normalized">The normalized photo the bag was cut out of.</param>
/// <param name="Corners">The corners that were used; null when no bag was found.</param>
/// <param name="Turned">
/// True when <paramref name="Bag"/> was turned 90° clockwise to make its long side horizontal.
/// </param>
public sealed record PreparedBag(
    ImageData Bag, ImageData Normalized, IReadOnlyList<ImagePoint>? Corners, bool Turned = false);

/// <summary>Stage 0 (architecture §2.2): normalize a photo and cut out the bag.</summary>
public interface IBagImagePreparer
{
    /// <param name="file">The photo file (JPEG, PNG, ...).</param>
    /// <param name="corners">Four corners set by the user, in any order; null to detect them.</param>
    /// <exception cref="UnusablePhotoException">The file is not an image, or the corners are unusable.</exception>
    PreparedBag Prepare(byte[] file, IReadOnlyList<ImagePoint>? corners = null);
}
