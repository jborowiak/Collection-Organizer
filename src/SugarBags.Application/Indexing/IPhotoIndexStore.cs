namespace SugarBags.Application.Indexing;

/// <param name="Corners">Corners set by the user (eight shares), or null to detect them.</param>
public sealed record PhotoToIndex(Guid PhotoId, Guid ItemId, string OriginalBlob, double[]? Corners);

public sealed record RotationEmbedding(int Degrees, float[] Embedding);

/// <summary>Everything indexing found out about a photo.</summary>
public sealed record IndexedPhoto(
    string NormalizedBlob,
    string ThumbnailBlob,
    string KeypointsBlob,
    long PHash,
    string ModelVersion,
    IReadOnlyList<RotationEmbedding> Embeddings,
    string? UprightBlob = null);

/// <summary>
/// What indexing reads and writes in the database. It works for all users, because it runs in the
/// background without one.
/// </summary>
public interface IPhotoIndexStore
{
    /// <returns>Null when the photo no longer exists.</returns>
    Task<PhotoToIndex?> FindAsync(Guid photoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks the photo as indexed and replaces its embeddings of the same model version.
    /// </summary>
    /// <returns>False when the photo no longer exists.</returns>
    Task<bool> SaveAsync(Guid photoId, IndexedPhoto result, CancellationToken cancellationToken = default);

    /// <summary>Does nothing when the photo no longer exists.</summary>
    Task MarkFailedAsync(Guid photoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The ids of all photos, oldest first. Failed ones go back to "Pending".
    /// </summary>
    Task<IReadOnlyList<Guid>> PrepareReindexAsync(CancellationToken cancellationToken = default);
}
