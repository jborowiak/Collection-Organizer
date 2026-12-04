using OpenCvSharp;

namespace SugarBags.Vision;

/// <summary>
/// Warps the area inside four corners into a flat rectangle whose long side is horizontal, so
/// that the same bag looks alike however the photo was taken. Which end is left or right stays
/// open; <see cref="RotationVariants"/> covers that with the 180° variant.
/// </summary>
public sealed class PerspectiveWarper
{
    /// <summary>
    /// The corners may come from <see cref="ICornerDetector"/> or from the user.
    /// The caller owns the result.
    /// </summary>
    public Mat Warp(Mat image, Quadrilateral corners) => Warp(image, corners, out _);

    /// <param name="turned">
    /// True when the bag stood upright in the photo and the result was turned 90° clockwise.
    /// </param>
    public Mat Warp(Mat image, Quadrilateral corners, out bool turned)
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
        turned = result.Height > result.Width;
        if (turned)
        {
            Cv2.Rotate(result, result, RotateFlags.Rotate90Clockwise);
        }

        return result;
    }
}
