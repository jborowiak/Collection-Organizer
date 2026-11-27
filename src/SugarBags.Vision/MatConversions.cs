using System.Runtime.InteropServices;
using OpenCvSharp;
using SugarBags.Application.Vision;

namespace SugarBags.Vision;

/// <summary>Conversions between OpenCV matrices and <see cref="ImageData"/>.</summary>
public static class MatConversions
{
    /// <summary>Copies a 3-channel 8-bit (BGR) matrix into an <see cref="ImageData"/>.</summary>
    public static ImageData ToImageData(this Mat image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (image.Empty() || image.Type() != MatType.CV_8UC3)
        {
            throw new ArgumentException("Expected a non-empty 8-bit BGR image.", nameof(image));
        }

        // A sub-matrix view has gaps between rows; a clone is always continuous.
        using var copy = image.IsContinuous() ? null : image.Clone();
        var source = copy ?? image;
        var pixels = new byte[source.Width * source.Height * 3];
        Marshal.Copy(source.Data, pixels, 0, pixels.Length);
        return new ImageData(source.Width, source.Height, pixels);
    }

    /// <summary>Creates a new BGR matrix owned by the caller.</summary>
    public static Mat ToMat(this ImageData image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var mat = new Mat(image.Height, image.Width, MatType.CV_8UC3);
        var pixels = image.Bgr.ToArray();
        Marshal.Copy(pixels, 0, mat.Data, pixels.Length);
        return mat;
    }
}
