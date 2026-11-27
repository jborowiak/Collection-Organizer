using OpenCvSharp;

namespace SugarBags.Vision;

/// <summary>Four corners in image pixel coordinates, clockwise from the top left.</summary>
public sealed record Quadrilateral(Point2f TopLeft, Point2f TopRight, Point2f BottomRight, Point2f BottomLeft)
{
    public IReadOnlyList<Point2f> Corners => [TopLeft, TopRight, BottomRight, BottomLeft];

    /// <summary>The rectangle covering a whole image.</summary>
    public static Quadrilateral FullImage(int width, int height) => new(
        new Point2f(0, 0),
        new Point2f(width - 1, 0),
        new Point2f(width - 1, height - 1),
        new Point2f(0, height - 1));

    /// <summary>Orders four points given in any order, e.g. corners dragged by the user.</summary>
    public static Quadrilateral FromUnordered(IReadOnlyList<Point2f> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Count != 4)
        {
            throw new ArgumentException("Exactly four points are required.", nameof(points));
        }

        var centerX = points.Average(p => p.X);
        var centerY = points.Average(p => p.Y);

        // With the y axis pointing down, an increasing angle goes clockwise on screen.
        var clockwise = points.OrderBy(p => Math.Atan2(p.Y - centerY, p.X - centerX)).ToArray();
        var start = Array.IndexOf(clockwise, clockwise.MinBy(p => p.X + p.Y));

        return new Quadrilateral(
            clockwise[start],
            clockwise[(start + 1) % 4],
            clockwise[(start + 2) % 4],
            clockwise[(start + 3) % 4]);
    }
}
