namespace SugarBags.Domain;

public sealed class ItemPhoto
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid ItemId { get; set; }

    public Item? Item { get; set; }

    public PhotoSide? Side { get; set; }

    public required string OriginalBlob { get; set; }

    /// <summary>Filled in by indexing, like the thumbnail, keypoints and hash.</summary>
    public string? NormalizedBlob { get; set; }

    public string? ThumbnailBlob { get; set; }

    /// <summary>
    /// The cut-out as the bag stood in the photo. Null when the normalized image already shows it
    /// that way.
    /// </summary>
    public string? UprightBlob { get; set; }

    public string? KeypointsBlob { get; set; }

    public long? PHash { get; set; }

    /// <summary>
    /// Corners set by the user: x and y of four points (eight values) as shares (0..1) of the
    /// upright photo. Null means that they are detected. Kept so that a photo can be indexed again.
    /// </summary>
    public double[]? Corners { get; set; }

    public IndexStatus IndexStatus { get; set; } = IndexStatus.Pending;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<PhotoEmbedding> Embeddings { get; } = [];
}
