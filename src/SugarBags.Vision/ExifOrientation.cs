using System.Buffers.Binary;
using OpenCvSharp;

namespace SugarBags.Vision;

/// <summary>Reads and applies the EXIF orientation tag of a JPEG file.</summary>
internal static class ExifOrientation
{
    private const ushort OrientationTag = 0x0112;

    /// <summary>Returns the orientation (1-8); 1 when the file is not a JPEG or has no valid tag.</summary>
    public static int Read(ReadOnlySpan<byte> file)
    {
        if (file.Length < 4 || file[0] != 0xFF || file[1] != 0xD8)
        {
            return 1;
        }

        var position = 2;
        while (position + 4 <= file.Length && file[position] == 0xFF)
        {
            var marker = file[position + 1];
            if (marker == 0xDA) // Start of scan: no more metadata.
            {
                break;
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(file[(position + 2)..]);
            if (length < 2 || position + 2 + length > file.Length)
            {
                break;
            }

            var segment = file.Slice(position + 4, length - 2);
            if (marker == 0xE1 && segment.StartsWith("Exif\0\0"u8))
            {
                return ReadFromTiff(segment[6..]);
            }

            position += 2 + length;
        }

        return 1;
    }

    /// <summary>Returns a new upright image.</summary>
    public static Mat Apply(Mat image, int orientation)
    {
        var result = new Mat();
        switch (orientation)
        {
            case 2:
                Cv2.Flip(image, result, FlipMode.Y);
                break;
            case 3:
                Cv2.Rotate(image, result, RotateFlags.Rotate180);
                break;
            case 4:
                Cv2.Flip(image, result, FlipMode.X);
                break;
            case 5:
                Cv2.Transpose(image, result);
                break;
            case 6:
                Cv2.Rotate(image, result, RotateFlags.Rotate90Clockwise);
                break;
            case 7:
                using (var transposed = new Mat())
                {
                    Cv2.Transpose(image, transposed);
                    Cv2.Rotate(transposed, result, RotateFlags.Rotate180);
                }

                break;
            case 8:
                Cv2.Rotate(image, result, RotateFlags.Rotate90Counterclockwise);
                break;
            default:
                image.CopyTo(result);
                break;
        }

        return result;
    }

    private static int ReadFromTiff(ReadOnlySpan<byte> tiff)
    {
        if (tiff.Length < 8)
        {
            return 1;
        }

        var littleEndian = tiff[0] == (byte)'I';
        var directory = ReadUInt32(tiff[4..], littleEndian);
        if (directory > tiff.Length - 2)
        {
            return 1;
        }

        var offset = (int)directory;
        var count = ReadUInt16(tiff[offset..], littleEndian);
        for (var i = 0; i < count; i++)
        {
            var entry = offset + 2 + (i * 12);
            if (entry + 12 > tiff.Length)
            {
                break;
            }

            if (ReadUInt16(tiff[entry..], littleEndian) == OrientationTag)
            {
                var value = ReadUInt16(tiff[(entry + 8)..], littleEndian);
                return value is >= 1 and <= 8 ? value : 1;
            }
        }

        return 1;
    }

    private static ushort ReadUInt16(ReadOnlySpan<byte> data, bool littleEndian) =>
        littleEndian ? BinaryPrimitives.ReadUInt16LittleEndian(data) : BinaryPrimitives.ReadUInt16BigEndian(data);

    private static uint ReadUInt32(ReadOnlySpan<byte> data, bool littleEndian) =>
        littleEndian ? BinaryPrimitives.ReadUInt32LittleEndian(data) : BinaryPrimitives.ReadUInt32BigEndian(data);
}
