using OpenCvSharp;
using SugarBags.Application;
using SugarBags.Application.Vision;

namespace SugarBags.Vision;

/// <summary>Normalize, find the corners (unless the user set them) and flatten the bag.</summary>
/// <param name="detector">Null switches detection off, so that the whole photo is used.</param>
public sealed class BagImagePreparer(ICornerDetector? detector) : IBagImagePreparer
{
    private readonly ImageNormalizer _normalizer = new();
    private readonly PerspectiveWarper _warper = new();

    public PreparedBag Prepare(byte[] file, IReadOnlyList<ImagePoint>? corners = null)
    {
        try
        {
            return PrepareCore(file, corners);
        }
        catch (Exception exception) when (exception is ArgumentException or OpenCVException)
        {
            throw new UnusablePhotoException(
                corners is null ? UserMessage.PhotoUnreadable : UserMessage.PhotoOrCornersUnusable,
                exception);
        }
    }

    private PreparedBag PrepareCore(byte[] file, IReadOnlyList<ImagePoint>? corners)
    {
        using var normalized = _normalizer.Normalize(file);
        var (width, height) = (normalized.Width, normalized.Height);

        Quadrilateral? area = null;
        if (corners is not null)
        {
            if (corners.Any(p => p.X is < 0 or > 1 || p.Y is < 0 or > 1))
            {
                throw new ArgumentException("Corners must lie inside the photo.", nameof(corners));
            }

            area = Quadrilateral.FromUnordered(
                corners.Select(p => new Point2f((float)(p.X * (width - 1)), (float)(p.Y * (height - 1)))).ToList());
        }
        else if (detector?.Detect(normalized) is { Found: true } detection)
        {
            area = detection.Corners;
        }

        var whole = normalized.ToImageData();
        if (area is null)
        {
            return new PreparedBag(whole, whole, null);
        }

        using var bag = _warper.Warp(normalized, area, out var turned);
        return new PreparedBag(
            bag.ToImageData(),
            whole,
            area.Corners.Select(p => new ImagePoint(p.X / (width - 1), p.Y / (height - 1))).ToList(),
            turned);
    }
}
