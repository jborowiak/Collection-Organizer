using OpenCvSharp;

namespace SugarBags.Vision.Tests;

public class PerspectiveWarperTests
{
    private readonly ColorCornerDetector _detector = new();
    private readonly PerspectiveWarper _warper = new();

    [Fact]
    public void DetectsAndFlattensAWarpedRectangle()
    {
        using var bag = TestImages.Bag();
        Point2f[] placed = [new(210, 170), new(590, 215), new(560, 470), new(175, 420)];
        using var scene = PlaceOnBackground(bag, placed, new Size(800, 640));

        var detection = _detector.Detect(scene);

        Assert.True(detection.Found);
        Assert.InRange(detection.Confidence, 0.5, 1.0);
        foreach (var (expected, actual) in placed.Zip(detection.Corners.Corners))
        {
            Assert.True(expected.DistanceTo(actual) < 15, $"Corner {actual} is far from {expected}.");
        }

        using var flat = _warper.Warp(scene, detection.Corners);
        using var resized = new Mat();
        Cv2.Resize(flat, resized, bag.Size());
        using var difference = new Mat();
        Cv2.Absdiff(bag, resized, difference);
        var mean = Cv2.Mean(difference);
        Assert.True((mean.Val0 + mean.Val1 + mean.Val2) / 3 < 15, $"Flattened image differs too much: {mean}.");
    }

    [Fact]
    public void WarpingTheFullImageKeepsIt()
    {
        using var bag = TestImages.Bag();

        using var result = _warper.Warp(bag, Quadrilateral.FullImage(bag.Width, bag.Height));

        Assert.Equal(bag.Size(), result.Size());
        Assert.InRange(Cv2.Norm(bag, result, NormTypes.INF), 0, 1);
    }

    [Fact]
    public void TurnsAnUprightBagSoThatItsLongSideIsHorizontal()
    {
        using var bag = TestImages.Bag();
        using var upright = new Mat();
        Cv2.Rotate(bag, upright, RotateFlags.Rotate90Counterclockwise);

        using var result = _warper.Warp(upright, Quadrilateral.FullImage(upright.Width, upright.Height), out var turned);

        Assert.True(turned);

        Assert.Equal(bag.Size(), result.Size());
        Assert.InRange(Cv2.Norm(bag, result, NormTypes.INF), 0, 1);
    }

    [Fact]
    public void OrdersUserCornersClockwiseFromTopLeft()
    {
        var quad = Quadrilateral.FromUnordered([new(90, 80), new(10, 12), new(8, 85), new(95, 5)]);

        Assert.Equal(
            [new Point2f(10, 12), new Point2f(95, 5), new Point2f(90, 80), new Point2f(8, 85)],
            quad.Corners);
    }

    private static Mat PlaceOnBackground(Mat bag, Point2f[] corners, Size size)
    {
        using var transform = Cv2.GetPerspectiveTransform(
            Quadrilateral.FullImage(bag.Width, bag.Height).Corners, corners);
        var scene = new Mat(size, MatType.CV_8UC3, new Scalar(60, 55, 50));
        Cv2.WarpPerspective(bag, scene, transform, size, InterpolationFlags.Linear, BorderTypes.Transparent);
        return scene;
    }
}
