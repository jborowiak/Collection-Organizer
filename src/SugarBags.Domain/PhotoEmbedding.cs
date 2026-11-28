namespace SugarBags.Domain;

/// <summary>The vector of one rotation of one photo.</summary>
public sealed class PhotoEmbedding
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid PhotoId { get; set; }

    public ItemPhoto? Photo { get; set; }

    /// <summary>Clockwise: 0, 90, 180 or 270.</summary>
    public int RotationDeg { get; set; }

    public required string ModelVersion { get; set; }

    /// <summary><see cref="EmbeddingModel.Dimensions"/> values of length 1.</summary>
    public required float[] Embedding { get; set; }
}
