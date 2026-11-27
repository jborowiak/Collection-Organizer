using OpenCvSharp;

namespace SugarBags.Vision;

/// <param name="Corners">The detected corners, or the full image when nothing was found.</param>
/// <param name="Confidence">0..1; 0 means that no quadrilateral was found.</param>
public sealed record CornerDetection(Quadrilateral Corners, double Confidence)
{
    public bool Found => Confidence > 0;
}

/// <summary>
/// Document-scanner corner detection (architecture §2.2 Stage 0):
/// edges, then contours, then the largest four-point polygon.
/// </summary>
public sealed class CornerDetector : ICornerDetector
{
    private const int WorkingSide = 500;

    // Bags (especially sticks) often cover only a small part of the photo.
    private const double MinAreaShare = 0.02;
    private const double MaxAreaShare = 0.95;

    // A corner closer than this to the frame (share of the long side) counts as on the border.
    private const double BorderMargin = 0.01;
    private const double MinEdgeSupport = 0.6;

    private static readonly (double Low, double High)[] CannyThresholds = [(30, 90), (60, 150), (90, 220)];

    public CornerDetection Detect(Mat image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (image.Empty())
        {
            throw new ArgumentException("The image is empty.", nameof(image));
        }

        var scale = Math.Min(1.0, (double)WorkingSide / Math.Max(image.Width, image.Height));
        using var small = new Mat();
        Cv2.Resize(image, small, new Size(), scale, scale, InterpolationFlags.Area);
        using var blurred = new Mat();
        Cv2.GaussianBlur(small, blurred, new Size(5, 5), 0);

        double imageArea = small.Width * small.Height;
        Point[]? best = null;
        double bestArea = 0;
        double bestFit = 0;

        // No single edge threshold suits both faint and busy backgrounds, so several are tried.
        foreach (var (low, high) in CannyThresholds)
        {
            using var edges = DetectEdges(blurred, low, high);
            Cv2.FindContours(edges, out Point[][] contours, out _, RetrievalModes.List, ContourApproximationModes.ApproxSimple);

            foreach (var contour in contours)
            {
                // The hull bridges notches such as the serrated edges of a bag.
                var hull = Cv2.ConvexHull(contour);
                var polygon = Cv2.ApproxPolyDP(hull, 0.02 * Cv2.ArcLength(hull, true), true);
                if (polygon.Length != 4 || !Cv2.IsContourConvex(polygon) || TouchesBorder(polygon, small.Size()))
                {
                    continue;
                }

                var area = Cv2.ContourArea(polygon);
                if (area <= bestArea || area < MinAreaShare * imageArea || area > MaxAreaShare * imageArea)
                {
                    continue;
                }

                // Reject outlines whose sides mostly cross areas without any edge.
                var support = EdgeSupport(polygon, edges);
                if (support < MinEdgeSupport)
                {
                    continue;
                }

                best = polygon;
                bestArea = area;

                // How well the four-point polygon describes the outline it came from.
                var hullArea = Cv2.ContourArea(hull);
                bestFit = support * Math.Min(area, hullArea) / Math.Max(area, hullArea);
            }
        }

        if (best is null)
        {
            return new CornerDetection(Quadrilateral.FullImage(image.Width, image.Height), 0);
        }

        var corners = best
            .Select(p => new Point2f(
                (float)Math.Clamp(p.X / scale, 0, image.Width - 1),
                (float)Math.Clamp(p.Y / scale, 0, image.Height - 1)))
            .ToArray();

        // A larger quadrilateral is more likely to be the bag than a detail printed on it.
        var sizeScore = Math.Min(1.0, bestArea / imageArea / 0.15);
        var confidence = bestFit * (0.5 + (0.5 * sizeScore));
        return new CornerDetection(Quadrilateral.FromUnordered(corners), confidence);
    }

    /// <summary>Edges of all colour channels, so that e.g. red on grey is not lost in grayscale.</summary>
    private static Mat DetectEdges(Mat image, double low, double high)
    {
        var combined = new Mat(image.Size(), MatType.CV_8UC1, Scalar.Black);
        for (var channel = 0; channel < 3; channel++)
        {
            using var plane = new Mat();
            Cv2.ExtractChannel(image, plane, channel);
            using var edges = new Mat();
            Cv2.Canny(plane, edges, low, high);
            Cv2.BitwiseOr(combined, edges, combined);
        }

        // Close small gaps so that the outline of the bag forms one contour.
        using var kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(5, 5));
        Cv2.MorphologyEx(combined, combined, MorphTypes.Close, kernel);
        return combined;
    }

    /// <summary>A bag lies inside the photo; outlines along the frame are background.</summary>
    private static bool TouchesBorder(Point[] polygon, Size size)
    {
        var margin = BorderMargin * Math.Max(size.Width, size.Height);
        return polygon.Count(p =>
            p.X <= margin || p.Y <= margin
            || p.X >= size.Width - 1 - margin || p.Y >= size.Height - 1 - margin) >= 2;
    }

    /// <summary>Share of the polygon's outline that lies on (or next to) an edge pixel.</summary>
    private static double EdgeSupport(Point[] polygon, Mat edges)
    {
        using var outline = new Mat(edges.Size(), MatType.CV_8UC1, Scalar.Black);
        Cv2.Polylines(outline, [polygon], true, Scalar.White);

        using var kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(7, 7));
        using var near = new Mat();
        Cv2.Dilate(edges, near, kernel);
        using var supported = new Mat();
        Cv2.BitwiseAnd(outline, near, supported);

        var total = Cv2.CountNonZero(outline);
        return total == 0 ? 0 : (double)Cv2.CountNonZero(supported) / total;
    }
}
