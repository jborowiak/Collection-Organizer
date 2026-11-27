using OpenCvSharp;

namespace SugarBags.Vision.Tests;

/// <summary>Generated images only: no personal photos in the repository.</summary>
internal static class TestImages
{
    /// <summary>A deliberately asymmetric "printed bag", so that rotations differ.</summary>
    public static Mat Bag(int width = 400, int height = 260)
    {
        var image = new Mat(height, width, MatType.CV_8UC3, new Scalar(225, 235, 240));
        Cv2.Rectangle(image, new Rect(0, 0, width, height / 4), new Scalar(40, 60, 170), -1);
        Cv2.Circle(image, new Point(width / 4, height * 5 / 8), height / 5, new Scalar(60, 140, 40), -1);
        Cv2.PutText(image, "CAFE 7", new Point(width * 4 / 10, height * 2 / 3), HersheyFonts.HersheyDuplex,
            height / 200.0, new Scalar(30, 30, 30), 3);
        Cv2.Line(image, new Point(width / 2, height * 4 / 5), new Point(width - 20, height - 20), new Scalar(160, 60, 20), 8);
        return image;
    }

    public static byte[] Encode(Mat image, string extension = ".png")
    {
        Cv2.ImEncode(extension, image, out var bytes);
        return bytes;
    }

    /// <summary>Inserts a minimal EXIF segment holding only the orientation tag into a JPEG.</summary>
    public static byte[] WithExifOrientation(byte[] jpeg, byte orientation)
    {
        byte[] segment =
        [
            0xFF, 0xE1, 0x00, 0x22,
            (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0,
            (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8,
            0, 1,
            0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, orientation, 0, 0,
            0, 0, 0, 0,
        ];
        return [.. jpeg[..2], .. segment, .. jpeg[2..]];
    }

    public static double Cosine(float[] a, float[] b) => a.Zip(b, (x, y) => (double)x * y).Sum();
}
