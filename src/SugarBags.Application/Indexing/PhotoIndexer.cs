using SugarBags.Application.Storage;
using SugarBags.Application.Vision;

namespace SugarBags.Application.Indexing;

/// <summary>
/// Makes a photo searchable (architecture §5.2): flatten the bag, store it with a thumbnail and its
/// local features, and compute an embedding for every rotation. Running it again replaces the results.
/// </summary>
public sealed class PhotoIndexer(
    IPhotoIndexStore store,
    IPhotoStorage storage,
    IBagImagePreparer preparer,
    IImageEmbedder embedder,
    IGeometricVerifier verifier,
    IPhotoImaging imaging)
{
    public const int ThumbnailSide = 300;

    private const int NormalizedQuality = 92;
    private const int ThumbnailQuality = 82;
    private const string Jpeg = "image/jpeg";

    /// <returns>False when the photo no longer exists.</returns>
    /// <exception cref="UnusablePhotoException">The file is not a readable image, or the corners are unusable.</exception>
    public async Task<bool> IndexAsync(Guid photoId, CancellationToken cancellationToken = default)
    {
        if (await store.FindAsync(photoId, cancellationToken) is not { } photo)
        {
            return false;
        }

        var original = await storage.DownloadAsync(PhotoContainer.Originals, photo.OriginalBlob, cancellationToken);
        var prepared = preparer.Prepare(original, Corners(photo.Corners));
        var bag = prepared.Bag;
        // Matching and comparing use the bag lying flat; people see it the way it was photographed.
        var upright = prepared.Turned ? imaging.TurnCounterclockwise(bag) : bag;

        var embeddings = imaging.Rotations(bag)
            .Select(r => new RotationEmbedding(r.Degrees, embedder.Embed(r.Image)))
            .ToList();
        var features = verifier.Extract(bag).Serialize();
        var normalized = imaging.EncodeJpeg(bag, NormalizedQuality);
        var thumbnail = imaging.EncodeJpeg(upright, ThumbnailQuality, ThumbnailSide);

        var name = $"{photo.ItemId:N}/{photo.PhotoId:N}";
        var result = new IndexedPhoto(
            $"{name}.jpg", $"{name}.jpg", $"{name}.bin", imaging.PerceptualHash(bag), embedder.ModelVersion, embeddings,
            prepared.Turned ? $"{name}-upright.jpg" : null);

        // The files first: once the photo says "Indexed", everything must be there.
        var files = new List<(PhotoContainer Container, string Name, byte[] Content, string Type)>
        {
            (PhotoContainer.Normalized, result.NormalizedBlob, normalized, Jpeg),
            (PhotoContainer.Thumbnails, result.ThumbnailBlob, thumbnail, Jpeg),
            (PhotoContainer.Keypoints, result.KeypointsBlob, features, "application/octet-stream"),
        };
        if (result.UprightBlob is not null)
        {
            files.Add((PhotoContainer.Normalized, result.UprightBlob, imaging.EncodeJpeg(upright, NormalizedQuality), Jpeg));
        }

        foreach (var file in files)
        {
            using var content = new MemoryStream(file.Content, writable: false);
            await storage.UploadAsync(file.Container, file.Name, content, file.Type, cancellationToken);
        }

        if (await store.SaveAsync(photoId, result, cancellationToken))
        {
            return true;
        }

        // Deleted while it was being indexed.
        foreach (var file in files)
        {
            await storage.DeleteAsync(file.Container, file.Name, cancellationToken);
        }

        return false;
    }

    private static List<ImagePoint>? Corners(double[]? values) =>
        values is null
            ? null
            : values.Chunk(2).Select(pair => new ImagePoint(pair[0], pair[1])).ToList();
}
