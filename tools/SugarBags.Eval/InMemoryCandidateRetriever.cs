using SugarBags.Application.DuplicateDetection;
using SugarBags.Application.Vision;

namespace SugarBags.Eval;

/// <summary>
/// Brute-force cosine search over the gallery, as the database will do it. The test set has no
/// names, so there is no text retrieval.
/// </summary>
internal sealed class InMemoryCandidateRetriever(IReadOnlyList<GalleryBag> gallery) : ICandidateRetriever
{
    private readonly Dictionary<Guid, GalleryBag> _byId = gallery.ToDictionary(g => g.ItemId);

    public Task<IReadOnlyList<RetrievedCandidate>> RetrieveAsync(
        CandidateQuery query, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<RetrievedCandidate>>(
            query.Embedding is { } embedding
                ? Rank(embedding).Take(query.VisualCount).ToList()
                : []);

    public Task<IReadOnlyList<ImageFeatures>> GetFeaturesAsync(Guid itemId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ImageFeatures>>([_byId[itemId].Features]);

    /// <summary>All bags, most similar first; a bag counts with its best rotation variant.</summary>
    public IEnumerable<RetrievedCandidate> Rank(float[] embedding) =>
        gallery
            .Select(bag => new RetrievedCandidate(
                bag.ItemId, bag.Embeddings.Max(e => VectorMath.CosineOfNormalized(embedding, e)), 0))
            .OrderByDescending(c => c.VisualSimilarity);
}
