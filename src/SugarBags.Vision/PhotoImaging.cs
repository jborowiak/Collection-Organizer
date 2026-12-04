using OpenCvSharp;
using SugarBags.Application.Vision;

namespace SugarBags.Vision;

/// <summary>Image operations with OpenCV. Thread-safe.</summary>
public sealed class PhotoImaging : IPhotoImaging
{
    private const int HashInput = 32;
    private const int HashSide = 8;

    public IReadOnlyList<RotatedImage> Rotations(ImageData bag)
    {
        using var image = bag.ToMat();
        var result = new List<RotatedImage>();
        foreach (var variant in RotationVariants.Create(image))
        {
            using (variant)
            {
                result.Add(new RotatedImage(variant.Degrees, variant.Image.ToImageData()));
            }
        }

        return result;
    }

    public ImageData TurnCounterclockwise(ImageData image)
    {
        using var source = image.ToMat();
        using var turned = new Mat();
        Cv2.Rotate(source, turned, RotateFlags.Rotate90Counterclockwise);
        return turned.ToImageData();
    }

    public byte[] EncodeJpeg(ImageData image, int quality, int? maxSide = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(quality, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(quality, 100);
        using var source = image.ToMat();
        using var small = new Mat();
        var longSide = Math.Max(source.Width, source.Height);
        var output = source;
        if (maxSide is { } limit && longSide > limit)
        {
            var scale = (double)limit / longSide;
            var size = new Size(
                Math.Max(1, (int)Math.Round(source.Width * scale)),
                Math.Max(1, (int)Math.Round(source.Height * scale)));
            Cv2.Resize(source, small, size, interpolation: InterpolationFlags.Area);
            output = small;
        }

        Cv2.ImEncode(".jpg", output, out var bytes, new ImageEncodingParam(ImwriteFlags.JpegQuality, quality));
        return bytes;
    }

    /// <summary>
    /// The usual DCT hash ("pHash"): the 8×8 lowest frequencies of a 32×32 grey copy, one bit each,
    /// set when above their median.
    /// </summary>
    public long PerceptualHash(ImageData image)
    {
        using var source = image.ToMat();
        using var gray = new Mat();
        Cv2.CvtColor(source, gray, ColorConversionCodes.BGR2GRAY);
        using var small = new Mat();
        Cv2.Resize(gray, small, new Size(HashInput, HashInput), interpolation: InterpolationFlags.Area);
        using var real = new Mat();
        small.ConvertTo(real, MatType.CV_32F);
        using var frequencies = new Mat();
        Cv2.Dct(real, frequencies);

        var values = new float[HashSide * HashSide];
        for (var y = 0; y < HashSide; y++)
        {
            for (var x = 0; x < HashSide; x++)
            {
                values[(y * HashSide) + x] = frequencies.At<float>(y, x);
            }
        }

        // The first value is the overall brightness, which would distort the median.
        var sorted = values.Skip(1).Order().ToArray();
        var median = sorted[sorted.Length / 2];

        long hash = 0;
        for (var i = 0; i < values.Length; i++)
        {
            if (values[i] > median)
            {
                hash |= 1L << i;
            }
        }

        return hash;
    }
}
