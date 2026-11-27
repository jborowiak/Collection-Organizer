using OpenCvSharp;

namespace SugarBags.Vision.Tests;

public class ImageNormalizerTests
{
    private readonly ImageNormalizer _normalizer = new();

    [Theory]
    [InlineData(3000, 2000, 1024, 683)]
    [InlineData(1500, 2048, 750, 1024)]
    [InlineData(300, 200, 300, 200)]
    public void LimitsTheLongSide(int width, int height, int expectedWidth, int expectedHeight)
    {
        using var source = TestImages.Bag(width, height);

        using var result = _normalizer.Normalize(TestImages.Encode(source));

        Assert.Equal(new Size(expectedWidth, expectedHeight), result.Size());
        Assert.Equal(MatType.CV_8UC3, result.Type());
    }

    // Where the red mark of the stored top-left corner must appear after applying each orientation.
    [Theory]
    [InlineData(1, false, false, false)]
    [InlineData(2, false, true, false)]
    [InlineData(3, false, true, true)]
    [InlineData(4, false, false, true)]
    [InlineData(5, true, false, false)]
    [InlineData(6, true, true, false)]
    [InlineData(7, true, true, true)]
    [InlineData(8, true, false, true)]
    public void AppliesExifOrientation(byte orientation, bool swapsSides, bool markRight, bool markBottom)
    {
        using var source = new Mat(80, 120, MatType.CV_8UC3, Scalar.White);
        Cv2.Rectangle(source, new Rect(0, 0, 40, 24), new Scalar(0, 0, 255), -1);
        var jpeg = TestImages.WithExifOrientation(TestImages.Encode(source, ".jpg"), orientation);

        using var result = _normalizer.Normalize(jpeg);

        Assert.Equal(swapsSides ? new Size(80, 120) : new Size(120, 80), result.Size());
        var pixel = result.At<Vec3b>(
            markBottom ? result.Height - 5 : 4,
            markRight ? result.Width - 5 : 4);
        Assert.True(pixel.Item2 > 150 && pixel.Item0 < 120, $"Expected the red mark, got {pixel}.");
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 1, 2, 3, 4, 5 })]
    public void RejectsUnreadableData(byte[] data)
    {
        Assert.Throws<ArgumentException>(() => _normalizer.Normalize(data));
    }
}
