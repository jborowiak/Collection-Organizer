using System.Numerics;
using OpenCvSharp;

namespace SugarBags.Vision.Tests;

public class PhotoImagingTests
{
    private readonly PhotoImaging _imaging = new();

    private static int Distance(long a, long b) => BitOperations.PopCount((ulong)(a ^ b));

    [Fact]
    public void HashSurvivesResizingAndRecompression()
    {
        using var bag = TestImages.Bag();
        using var small = new Mat();
        Cv2.Resize(bag, small, new Size(), 0.5, 0.5, InterpolationFlags.Area);
        using var recompressed = Cv2.ImDecode(
            _imaging.EncodeJpeg(small.ToImageData(), quality: 60), ImreadModes.Color);

        var distance = Distance(
            _imaging.PerceptualHash(bag.ToImageData()),
            _imaging.PerceptualHash(recompressed.ToImageData()));

        Assert.InRange(distance, 0, 6);
    }

    [Fact]
    public void HashOfADifferentPictureIsFarAway()
    {
        using var bag = TestImages.Bag();
        using var turned = new Mat();
        Cv2.Rotate(bag, turned, RotateFlags.Rotate180);

        var distance = Distance(
            _imaging.PerceptualHash(bag.ToImageData()),
            _imaging.PerceptualHash(turned.ToImageData()));

        Assert.InRange(distance, 16, 64);
    }

    [Theory]
    [InlineData(300, 300, 195)]
    [InlineData(1000, 400, 260)] // never enlarged
    [InlineData(null, 400, 260)]
    public void JpegIsShrunkToTheLimit(int? maxSide, int width, int height)
    {
        using var bag = TestImages.Bag();

        using var result = Cv2.ImDecode(
            _imaging.EncodeJpeg(bag.ToImageData(), quality: 80, maxSide), ImreadModes.Color);

        Assert.Equal((width, height), (result.Width, result.Height));
    }

    [Fact]
    public void RotationsCarryTheirAngle()
    {
        using var bag = TestImages.Bag();

        var rotations = _imaging.Rotations(bag.ToImageData());

        Assert.Equal([0, 180], rotations.Select(r => r.Degrees));
        Assert.All(rotations, r => Assert.Equal((400, 260), (r.Image.Width, r.Image.Height)));
    }
}
