using OpenCvSharp;
using SugarBags.Application.Vision;

namespace SugarBags.Vision.Tests;

public class SiftVerifierTests
{
    private readonly SiftVerifier _verifier = new();

    /// <summary>A "print" with plenty of detail, different for every seed.</summary>
    private static Mat Print(int seed)
    {
        var random = new Random(seed);
        var image = new Mat(400, 600, MatType.CV_8UC3, new Scalar(235, 235, 235));
        for (var i = 0; i < 120; i++)
        {
            var color = new Scalar(random.Next(200), random.Next(200), random.Next(200));
            var at = new Point(random.Next(560), random.Next(30, 390));
            Cv2.PutText(image, ((char)('A' + random.Next(26))).ToString(), at, HersheyFonts.HersheyComplex,
                0.6 + random.NextDouble(), color, 2);
        }

        return image;
    }

    private ImageFeatures Features(Mat image) => _verifier.Extract(image.ToImageData());

    [Fact]
    public void SameDesignSeenAtAnAngleHasManyInliers()
    {
        using var print = Print(1);
        using var transform = Cv2.GetPerspectiveTransform(
            Quadrilateral.FullImage(600, 400).Corners,
            new Point2f[] { new(40, 20), new(570, 50), new(590, 380), new(15, 350) });
        using var tilted = new Mat();
        Cv2.WarpPerspective(print, tilted, transform, new Size(600, 400), borderValue: new Scalar(90, 90, 90));
        Cv2.Rotate(tilted, tilted, RotateFlags.Rotate180);

        Assert.True(_verifier.CountInliers(Features(tilted), Features(print)) >= 50);
    }

    [Fact]
    public void DifferentDesignHasFewInliers()
    {
        using var first = Print(1);
        using var second = Print(2);

        // The same letters in the same font give a few chance matches.
        Assert.True(_verifier.CountInliers(Features(first), Features(second)) < 40);
    }

    [Fact]
    public void MirrorImageDoesNotCount()
    {
        using var print = Print(1);
        using var mirrored = new Mat();
        Cv2.Flip(print, mirrored, FlipMode.Y);

        Assert.True(_verifier.CountInliers(Features(mirrored), Features(print)) < 15);
    }

    [Fact]
    public void PlainImageHasNoFeaturesAndNoInliers()
    {
        using var blank = new Mat(200, 300, MatType.CV_8UC3, new Scalar(128, 128, 128));
        using var print = Print(1);

        var features = Features(blank);

        Assert.Equal(0, features.Count);
        Assert.Equal(0, _verifier.CountInliers(features, Features(print)));
        Assert.Equal(0, _verifier.CountInliers(Features(print), features));
    }

    [Fact]
    public void KeepsAtMostTheLimitOfKeypoints()
    {
        using var noise = new Mat(600, 800, MatType.CV_8UC3);
        Cv2.SetTheRNG(1);
        Cv2.Randu(noise, Scalar.All(0), Scalar.All(255));

        Assert.InRange(Features(noise).Count, 1, SiftVerifier.MaxKeypoints);
    }

    [Fact]
    public void StoredFeaturesGiveTheSameResult()
    {
        using var print = Print(1);
        var features = Features(print);

        var restored = ImageFeatures.Deserialize(features.Serialize());

        Assert.Equal(128, restored.DescriptorLength);
        Assert.Equal(_verifier.CountInliers(features, features), _verifier.CountInliers(features, restored));
    }
}
