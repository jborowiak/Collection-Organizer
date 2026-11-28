using System.Diagnostics;
using SugarBags.Application.Vision;

namespace SugarBags.Application.DuplicateDetection;

/// <param name="Photo">The query photo file; null for a check by name only.</param>
/// <param name="Name">The entered name; optional when there is a photo.</param>
/// <param name="Corners">Corners set by the user; null to detect them.</param>
public sealed record DuplicateCheckRequest(byte[]? Photo, string? Name = null, IReadOnlyList<ImagePoint>? Corners = null);

/// <summary>What was computed from the query photo.</summary>
public sealed record QueryPhoto(PreparedBag Prepared, float[] Embedding);

/// <param name="Preparation">Normalizing, cropping and embedding the query photo.</param>
/// <param name="Retrieval">Finding the shortlist.</param>
/// <param name="Extraction">Finding the query photo's local features.</param>
/// <param name="Verification">Loading and matching the features of the shortlisted candidates, and fusion.</param>
public sealed record DuplicateCheckTimings(
    TimeSpan Preparation, TimeSpan Retrieval, TimeSpan Extraction, TimeSpan Verification, int VerifiedCandidates)
{
    public TimeSpan Total => Preparation + Retrieval + Extraction + Verification;
}

/// <param name="Candidates">What the user sees: best first, without hidden ones.</param>
/// <param name="Shortlist">Every scored candidate, best first, including hidden ones.</param>
public sealed record DuplicateCheckResult(
    IReadOnlyList<ScoredCandidate> Candidates,
    IReadOnlyList<ScoredCandidate> Shortlist,
    QueryPhoto? Query,
    DuplicateCheckTimings Timings);

/// <summary>
/// "Check if I already have it": prepare the photo, retrieve a shortlist, verify it and fuse the
/// signals (architecture §2.2). Used by both the API and the evaluation tool.
/// </summary>
public sealed class DuplicateDetectionPipeline
{
    private readonly IBagImagePreparer _preparer;
    private readonly IImageEmbedder _embedder;
    private readonly IGeometricVerifier _verifier;
    private readonly ICandidateRetriever _retriever;
    private readonly DuplicateDetectionOptions _options;
    private readonly ScoreFusion _fusion;

    public DuplicateDetectionPipeline(
        IBagImagePreparer preparer,
        IImageEmbedder embedder,
        IGeometricVerifier verifier,
        ICandidateRetriever retriever,
        DuplicateDetectionOptions options)
    {
        _preparer = preparer;
        _embedder = embedder;
        _verifier = verifier;
        _retriever = retriever;
        _options = options;
        _fusion = new ScoreFusion(options);
    }

    /// <exception cref="ArgumentException">Neither a photo nor a name was given, or the photo is unreadable.</exception>
    public async Task<DuplicateCheckResult> CheckAsync(
        DuplicateCheckRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var name = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name.Trim();
        var file = request.Photo is { Length: > 0 } ? request.Photo : null;
        if (file is null && name is null)
        {
            throw new ArgumentException("A photo or a name is required.", nameof(request));
        }

        var start = Stopwatch.GetTimestamp();
        QueryPhoto? photo = null;
        if (file is not null)
        {
            var prepared = _preparer.Prepare(file, request.Corners);
            photo = new QueryPhoto(prepared, _embedder.Embed(prepared.Bag));
        }

        var preparation = Stopwatch.GetElapsedTime(start);

        start = Stopwatch.GetTimestamp();
        var retrieved = await _retriever.RetrieveAsync(
            new CandidateQuery(photo?.Embedding, name, _options.VisualCandidates, _options.TextCandidates),
            cancellationToken);
        var retrieval = Stopwatch.GetElapsedTime(start);

        start = Stopwatch.GetTimestamp();
        var features = photo is null ? null : _verifier.Extract(photo.Prepared.Bag);
        var extraction = Stopwatch.GetElapsedTime(start);

        start = Stopwatch.GetTimestamp();
        // Load everything first, because the retriever need not be thread-safe; then match the
        // candidates in parallel, which the verifier allows.
        var toVerify = new List<(Guid ItemId, IReadOnlyList<ImageFeatures> Stored)>();
        foreach (var candidate in retrieved)
        {
            if (features is not null && candidate.VisualSimilarity is not null)
            {
                toVerify.Add((candidate.ItemId, await _retriever.GetFeaturesAsync(candidate.ItemId, cancellationToken)));
            }
        }

        var counts = new int[toVerify.Count];
        Parallel.For(
            0,
            toVerify.Count,
            new ParallelOptions { CancellationToken = cancellationToken },
            i => counts[i] = toVerify[i].Stored
                .Select(s => _verifier.CountInliers(features!, s))
                .DefaultIfEmpty(0)
                .Max());
        var inliers = toVerify.Select((c, i) => (c.ItemId, counts[i])).ToDictionary(c => c.ItemId, c => c.Item2);

        var signals = retrieved
            .Select(c => new CandidateSignals(
                c.ItemId,
                features is null ? null : c.VisualSimilarity,
                inliers.TryGetValue(c.ItemId, out var count) ? count : null,
                c.TextSimilarity))
            .ToList();

        var shortlist = _fusion.Rank(signals);
        var verification = Stopwatch.GetElapsedTime(start);

        return new DuplicateCheckResult(
            shortlist.Where(c => c.Tier != ConfidenceTier.Hidden).Take(_options.MaxResults).ToList(),
            shortlist,
            photo,
            new DuplicateCheckTimings(preparation, retrieval, extraction, verification, toVerify.Count));
    }
}
