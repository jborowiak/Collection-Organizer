namespace SugarBags.Application.Storage;

public enum PhotoContainer
{
    Originals,
    Normalized,
    Thumbnails,
    Keypoints,

    /// <summary>Photos of duplicate checks; deleted after a few days.</summary>
    Queries,
}

/// <summary>The files belonging to photos.</summary>
public interface IPhotoStorage
{
    /// <summary>Stores a file, replacing one of the same name.</summary>
    Task UploadAsync(
        PhotoContainer container, string name, Stream content, string contentType,
        CancellationToken cancellationToken = default);

    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    Task<byte[]> DownloadAsync(PhotoContainer container, string name, CancellationToken cancellationToken = default);

    /// <returns>False when there was no such file.</returns>
    Task<bool> DeleteAsync(PhotoContainer container, string name, CancellationToken cancellationToken = default);

    /// <summary>An address that lets whoever has it read this one file for a short time.</summary>
    Task<Uri> GetReadUrlAsync(PhotoContainer container, string name, CancellationToken cancellationToken = default);
}
