using System.Buffers.Binary;

namespace SugarBags.Application.Vision;

/// <summary>
/// The local features of one image: keypoint positions and one descriptor per keypoint.
/// Stored for every collection photo, so that only the query photo is analysed at check time.
/// </summary>
/// <remarks>
/// File format, little-endian: "SBKP", version byte, keypoint count (int32), descriptor length
/// (int32), count × (x, y) as float32, count × descriptor length bytes.
/// </remarks>
public sealed class ImageFeatures
{
    private const byte FormatVersion = 1;
    private const int HeaderLength = 13;

    private readonly float[] _positions;
    private readonly byte[] _descriptors;

    /// <param name="positions">x and y of every keypoint, in pixels.</param>
    /// <param name="descriptors">The descriptors, one after the other.</param>
    public ImageFeatures(float[] positions, byte[] descriptors, int descriptorLength)
    {
        ArgumentNullException.ThrowIfNull(positions);
        ArgumentNullException.ThrowIfNull(descriptors);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(descriptorLength);
        if (positions.Length % 2 != 0 || descriptors.LongLength != (long)(positions.Length / 2) * descriptorLength)
        {
            throw new ArgumentException("Expected two coordinates and one descriptor per keypoint.");
        }

        _positions = positions;
        _descriptors = descriptors;
        DescriptorLength = descriptorLength;
    }

    private static ReadOnlySpan<byte> Magic => "SBKP"u8;

    public int Count => _positions.Length / 2;

    public int DescriptorLength { get; }

    public ReadOnlySpan<float> Positions => _positions;

    public ReadOnlySpan<byte> Descriptors => _descriptors;

    public byte[] Serialize()
    {
        var file = new byte[HeaderLength + (_positions.Length * sizeof(float)) + _descriptors.Length];
        var span = file.AsSpan();
        Magic.CopyTo(span);
        span[4] = FormatVersion;
        BinaryPrimitives.WriteInt32LittleEndian(span[5..], Count);
        BinaryPrimitives.WriteInt32LittleEndian(span[9..], DescriptorLength);
        var offset = HeaderLength;
        foreach (var value in _positions)
        {
            BinaryPrimitives.WriteSingleLittleEndian(span[offset..], value);
            offset += sizeof(float);
        }

        _descriptors.CopyTo(span[offset..]);
        return file;
    }

    /// <exception cref="InvalidDataException">The data is not a complete feature file.</exception>
    public static ImageFeatures Deserialize(ReadOnlySpan<byte> file)
    {
        if (file.Length < HeaderLength || !file[..4].SequenceEqual(Magic) || file[4] != FormatVersion)
        {
            throw new InvalidDataException("Not a keypoint file of a supported version.");
        }

        var count = BinaryPrimitives.ReadInt32LittleEndian(file[5..]);
        var length = BinaryPrimitives.ReadInt32LittleEndian(file[9..]);
        if (count < 0 || length <= 0 || file.Length - HeaderLength != count * ((2L * sizeof(float)) + length))
        {
            throw new InvalidDataException("The keypoint file is damaged.");
        }

        var positions = new float[count * 2];
        for (var i = 0; i < positions.Length; i++)
        {
            positions[i] = BinaryPrimitives.ReadSingleLittleEndian(file[(HeaderLength + (i * sizeof(float)))..]);
        }

        return new ImageFeatures(positions, file[(HeaderLength + (positions.Length * sizeof(float)))..].ToArray(), length);
    }
}
