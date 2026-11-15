namespace SugarBags.Domain;

/// <summary>
/// Identifies the image-embedding model. Stored with every embedding
/// (<c>PHOTO_EMBEDDING.ModelVersion</c>) so photos can be re-indexed when the model changes.
/// Keep in sync with <c>models/model.lock</c>.
/// </summary>
public static class EmbeddingModel
{
    /// <summary>DINOv2 ViT-S/14, ONNX export, first version.</summary>
    public const string Version = "dinov2-vits14-onnx-1";

    /// <summary>Length of the embedding vector (the <c>vector(384)</c> column).</summary>
    public const int Dimensions = 384;
}
