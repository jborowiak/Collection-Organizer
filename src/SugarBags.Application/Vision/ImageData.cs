namespace SugarBags.Application.Vision;

/// <summary>
/// A decoded image, independent of any imaging library: 8-bit pixels in B, G, R order,
/// row by row from the top, without padding.
/// </summary>
public sealed class ImageData
{
    public ImageData(int width, int height, byte[] bgr)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentNullException.ThrowIfNull(bgr);
        if (bgr.LongLength != (long)width * height * 3)
        {
            throw new ArgumentException("Pixel buffer length must be width * height * 3.", nameof(bgr));
        }

        Width = width;
        Height = height;
        Bgr = bgr;
    }

    public int Width { get; }

    public int Height { get; }

    public ReadOnlyMemory<byte> Bgr { get; }
}
