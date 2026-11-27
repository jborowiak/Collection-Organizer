using OpenCvSharp;

namespace SugarBags.Vision;

/// <summary>
/// Corner detection by colour separation: GrabCut learns the colours of the photo's margin
/// (background) and of its inner part, splits them, and four corners are fitted around the
/// largest separated object. Assumes the bag does not reach the margin of the photo.
/// </summary>
public sealed class ColorCornerDetector : ICornerDetector
{
    private const int WorkingSide = 400;
    private const int Iterations = 5;

    // Share of each side that is taken to be background.
    private const double Margin = 0.06;

    private const double MinAreaShare = 0.015;

    // An object filling nearly the whole inner part means that nothing was separated.
    private const double MaxShareOfInnerPart = 0.9;

    // Below this overlap a simplified polygon describes the object worse than a rotated rectangle.
    private const double MinPolygonFit = 0.9;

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

        var inner = new Rect(
            (int)(small.Width * Margin),
            (int)(small.Height * Margin),
            (int)(small.Width * (1 - (2 * Margin))),
            (int)(small.Height * (1 - (2 * Margin))));
        var notFound = new CornerDetection(Quadrilateral.FullImage(image.Width, image.Height), 0);
        if (inner.Width < 2 || inner.Height < 2)
        {
            return notFound;
        }

        using var foreground = Separate(small, inner);
        Cv2.FindContours(foreground, out Point[][] contours, out _, RetrievalModes.External, ContourApproximationModes.ApproxSimple);
        var contour = contours.MaxBy(c => Cv2.ContourArea(c));
        if (contour is null)
        {
            return notFound;
        }

        var hull = Cv2.ConvexHull(contour);
        var area = Cv2.ContourArea(hull);
        if (area < MinAreaShare * small.Width * small.Height || area > MaxShareOfInnerPart * inner.Width * inner.Height)
        {
            return notFound;
        }

        var (points, fit) = FitFourCorners(hull);
        var corners = points
            .Select(p => new Point2f(
                (float)Math.Clamp(p.X / scale, 0, image.Width - 1),
                (float)Math.Clamp(p.Y / scale, 0, image.Height - 1)))
            .ToArray();

        // Confidence: how rectangular the object is and how well the corners enclose it.
        var solidity = Cv2.ContourArea(contour) / area;
        return new CornerDetection(Quadrilateral.FromUnordered(corners), Math.Clamp(fit * solidity, 0.01, 1));
    }

    /// <summary>Returns a mask that is white where the object is.</summary>
    private static Mat Separate(Mat image, Rect inner)
    {
        using var mask = new Mat(image.Size(), MatType.CV_8UC1, Scalar.Black);
        using var backgroundModel = new Mat();
        using var foregroundModel = new Mat();

        // GrabCut starts from random colour clusters; a fixed seed makes results repeatable.
        Cv2.SetTheRNG(1);
        Cv2.GrabCut(image, mask, inner, backgroundModel, foregroundModel, Iterations, GrabCutModes.InitWithRect);

        // The mask values 1 (foreground) and 3 (probably foreground) both have the lowest bit set.
        var result = new Mat();
        Cv2.BitwiseAnd(mask, Scalar.All(1), result);
        Cv2.Multiply(result, Scalar.All(255), result);

        // Remove thin connections and specks, then fill small holes.
        using var kernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(5, 5));
        Cv2.MorphologyEx(result, result, MorphTypes.Open, kernel);
        Cv2.MorphologyEx(result, result, MorphTypes.Close, kernel);
        return result;
    }

    /// <summary>
    /// Prefers a four-point polygon, which keeps the perspective; falls back to the smallest
    /// rotated rectangle when the outline cannot be simplified well.
    /// </summary>
    private static (Point2f[] Corners, double Fit) FitFourCorners(Point[] hull)
    {
        var area = Cv2.ContourArea(hull);
        var perimeter = Cv2.ArcLength(hull, true);
        for (var tolerance = 0.01; tolerance <= 0.08; tolerance += 0.005)
        {
            var polygon = Cv2.ApproxPolyDP(hull, tolerance * perimeter, true);
            if (polygon.Length == 4)
            {
                var polygonArea = Cv2.ContourArea(polygon);
                var fit = Math.Min(area, polygonArea) / Math.Max(area, polygonArea);
                if (fit >= MinPolygonFit)
                {
                    return (polygon.Select(p => new Point2f(p.X, p.Y)).ToArray(), fit);
                }
            }

            if (polygon.Length <= 4)
            {
                break;
            }
        }

        var rectangle = Cv2.MinAreaRect(hull);
        var rectangleArea = (double)rectangle.Size.Width * rectangle.Size.Height;
        return (rectangle.Points(), rectangleArea > 0 ? Math.Min(1, area / rectangleArea) : 0);
    }
}
