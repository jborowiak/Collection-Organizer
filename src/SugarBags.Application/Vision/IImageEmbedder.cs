namespace SugarBags.Application.Vision;

/// <summary>Turns an image of a bag into a vector that can be compared by cosine similarity.</summary>
public interface IImageEmbedder
{
    /// <summary>Version string stored with every embedding.</summary>
    string ModelVersion { get; }

    /// <summary>
    /// Returns an L2-normalized embedding. The image should already be cropped to the bag.
    /// Safe to call from several threads.
    /// </summary>
    float[] Embed(ImageData image);
}
