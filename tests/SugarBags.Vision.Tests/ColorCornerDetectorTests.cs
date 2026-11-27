using OpenCvSharp;

namespace SugarBags.Vision.Tests;

public class ColorCornerDetectorTests
{
    private readonly ColorCornerDetector _detector = new();

    [Fact]
    public void FindsABagOnATexturedBackground()
    {
        using var bag = TestImages.Bag();
        Point2f[] placed = [new(210, 170), new(590, 215), new(560, 470), new(175, 420)];
        using var transform = Cv2.GetPerspectiveTransform(
            Quadrilateral.FullImage(bag.Width, bag.Height).Corners, placed);
        using var scene = new Mat(640, 800, MatType.CV_8UC3, new Scalar(60, 55, 50));
        for (var x = 0; x < 800; x += 12)
        {
            Cv2.Line(scene, new Point(x, 0), new Point(x + 40, 640), new Scalar(80, 75, 65), 3);
        }

        Cv2.WarpPerspective(bag, scene, transform, scene.Size(), InterpolationFlags.Linear, BorderTypes.Transparent);

        var detection = _detector.Detect(scene);

        Assert.True(detection.Found);
        foreach (var (expected, actual) in placed.Zip(detection.Corners.Corners))
        {
            Assert.True(expected.DistanceTo(actual) < 15, $"Corner {actual} is far from {expected}.");
        }
    }

    [Fact]
    public void ReturnsTheFullImageWhenNothingStandsOut()
    {
        using var blank = new Mat(300, 400, MatType.CV_8UC3, new Scalar(128, 128, 128));

        var detection = _detector.Detect(blank);

        Assert.False(detection.Found);
        Assert.Equal(Quadrilateral.FullImage(400, 300), detection.Corners);
    }
}
