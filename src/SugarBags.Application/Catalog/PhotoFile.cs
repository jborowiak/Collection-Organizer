namespace SugarBags.Application.Catalog;

public sealed record PhotoFormat(string ContentType, string Extension);

/// <summary>Which uploads are accepted as photos.</summary>
public static class PhotoFile
{
    public const int MaxBytes = 20 * 1024 * 1024;

    public static readonly PhotoFormat Jpeg = new("image/jpeg", ".jpg");
    public static readonly PhotoFormat Png = new("image/png", ".png");
    public static readonly PhotoFormat WebP = new("image/webp", ".webp");

    /// <summary>
    /// The format according to the content itself; the name and content type sent with an upload
    /// are not trusted. Null when it is none of the accepted formats.
    /// </summary>
    public static PhotoFormat? Check(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return Jpeg;
        }

        if (content.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return Png;
        }

        return content.Length >= 12 && content[..4].SequenceEqual("RIFF"u8) && content[8..12].SequenceEqual("WEBP"u8)
            ? WebP
            : null;
    }
}
