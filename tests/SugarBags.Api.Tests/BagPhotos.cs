using OpenCvSharp;

namespace SugarBags.Api.Tests;

/// <summary>Generated "photos": an elongated printed bag on a striped table. No personal pictures.</summary>
internal static class BagPhotos
{
    /// <param name="design">The same number gives the same print.</param>
    /// <param name="angle">Degrees by which the camera was turned.</param>
    public static byte[] Bag(int design, double angle = 0)
    {
        var random = new Random(design);
        Scalar Color() => new(random.Next(170), random.Next(170), random.Next(170));

        using var scene = new Mat(600, 900, MatType.CV_8UC3, new Scalar(60, 55, 50));
        for (var x = 0; x < 900; x += 14)
        {
            Cv2.Line(scene, new Point(x, 0), new Point(x + 40, 600), new Scalar(80, 75, 65), 3);
        }

        Cv2.Rectangle(scene, new Rect(150, 200, 600, 190), new Scalar(225, 235, 240), -1);
        Cv2.Rectangle(scene, new Rect(150, 200, 60 + random.Next(80), 190), Color(), -1);
        // Plenty of letters give the detail matching something to hold on to.
        for (var row = 0; row < 4; row++)
        {
            var text = new string(Enumerable.Range(0, 17).Select(_ => (char)('A' + random.Next(26))).ToArray());
            Cv2.PutText(scene, text, new Point(300, 240 + (row * 40)), HersheyFonts.HersheyComplex, 0.9, Color(), 2);
        }

        if (angle != 0)
        {
            using var turn = Cv2.GetRotationMatrix2D(new Point2f(450, 300), angle, 1);
            Cv2.WarpAffine(scene, scene, turn, scene.Size(), borderMode: BorderTypes.Reflect);
        }

        Cv2.ImEncode(".jpg", scene, out var bytes);
        return bytes;
    }

    public static byte[] PlainTable()
    {
        using var scene = new Mat(600, 900, MatType.CV_8UC3, new Scalar(128, 128, 128));
        Cv2.ImEncode(".jpg", scene, out var bytes);
        return bytes;
    }
}
