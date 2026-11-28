namespace SugarBags.Application.Vision;

/// <summary>Stage 2 (architecture §2.2): do the fine details of two images line up?</summary>
public interface IGeometricVerifier
{
    /// <summary>Finds the local features of a cropped bag image. Safe to call from several threads.</summary>
    ImageFeatures Extract(ImageData image);

    /// <summary>
    /// The number of feature matches that agree on one perspective mapping from the query to the
    /// candidate. Safe to call from several threads.
    /// </summary>
    int CountInliers(ImageFeatures query, ImageFeatures candidate);
}
