using SugarBags.Application.Vision;

namespace SugarBags.Application.DuplicateDetection;

/// <param name="Embedding">The query photo's embedding; null for a check by name only.</param>
/// <param name="Name">The entered name; null when none was entered.</param>
public sealed record CandidateQuery(float[]? Embedding, string? Name, int VisualCount, int TextCount);

/// <param name="VisualSimilarity">
/// Best cosine similarity over all photos and rotation variants of the item. Null when the query
/// or the item has no photo. Also set for items that were found by name.
/// </param>
/// <param name="TextSimilarity">Name similarity 0..1; 0 when no name was entered.</param>
public sealed record RetrievedCandidate(Guid ItemId, double? VisualSimilarity, double TextSimilarity);

/// <summary>Stage 1 (architecture §2.2): the shortlist out of the whole collection.</summary>
public interface ICandidateRetriever
{
    /// <summary>The union of the closest items by image and by name, each item once.</summary>
    Task<IReadOnlyList<RetrievedCandidate>> RetrieveAsync(CandidateQuery query, CancellationToken cancellationToken = default);

    /// <summary>The stored local features of every photo of an item.</summary>
    Task<IReadOnlyList<ImageFeatures>> GetFeaturesAsync(Guid itemId, CancellationToken cancellationToken = default);
}
