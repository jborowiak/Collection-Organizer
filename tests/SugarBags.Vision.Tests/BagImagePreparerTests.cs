using OpenCvSharp;
using SugarBags.Application.Vision;

namespace SugarBags.Vision.Tests;

public class BagImagePreparerTests
{
    private static byte[] Photo()
    {
        using var image = new Mat(400, 800, MatType.CV_8UC3, new Scalar(80, 90, 100));
        return TestImages.Encode(image);
    }

    [Fact]
    public void UsesTheCornersOfTheUser()
    {
        ImagePoint[] corners = [new(0.75, 0.75), new(0.25, 0.25), new(0.25, 0.75), new(0.75, 0.25)];

        var prepared = new BagImagePreparer(detector: null).Prepare(Photo(), corners);

        Assert.InRange(prepared.Bag.Width, 399, 402);
        Assert.InRange(prepared.Bag.Height, 199, 202);
        Assert.Equal((800, 400), (prepared.Normalized.Width, prepared.Normalized.Height));
        Assert.Equal(4, prepared.Corners!.Count);
        Assert.Equal(0.25, prepared.Corners[0].X, 3);
    }

    [Fact]
    public void UsesTheWholePhotoWithoutCornersOrDetector()
    {
        var prepared = new BagImagePreparer(detector: null).Prepare(Photo());

        Assert.Null(prepared.Corners);
        Assert.Equal((800, 400), (prepared.Bag.Width, prepared.Bag.Height));
    }

    [Fact]
    public void RejectsCornersOutsideThePhoto() =>
        Assert.Throws<UnusablePhotoException>(() => new BagImagePreparer(detector: null)
            .Prepare(Photo(), [new(0, 0), new(1.2, 0), new(1, 1), new(0, 1)]));
}
