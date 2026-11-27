using OpenCvSharp;

namespace SugarBags.Vision;

/// <summary>Warps the area inside four corners into a flat rectangle.</summary>
public sealed class PerspectiveWarper
{
    /// <summary>
    /// The corners may come from <see cref="CornerDetector"/> or from the user.
    /// The caller owns the result.
    /// </summary>
    public Mat Warp(Mat image, Quadrilateral corners)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(corners);

        // Corners are pixel positions, so a side spanning positions 0..n-1 is n pixels long.
        var width = (int)Math.Round(Math.Max(
            corners.TopLeft.DistanceTo(corners.TopRight),
            corners.BottomLeft.DistanceTo(corners.BottomRight))) + 1;
        var height = (int)Math.Round(Math.Max(
            corners.TopLeft.DistanceTo(corners.BottomLeft),
            corners.TopRight.DistanceTo(corners.BottomRight))) + 1;
        if (width < 2 || height < 2)
        {
            throw new ArgumentException("The corners enclose no area.", nameof(corners));
        }

        using var transform = Cv2.GetPerspectiveTransform(
            corners.Corners,
            Quadrilateral.FullImage(width, height).Corners);
        var result = new Mat();
        Cv2.WarpPerspective(image, result, transform, new Size(width, height), InterpolationFlags.Linear, BorderTypes.Replicate);
        return result;
    }
}
