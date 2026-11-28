using System.Diagnostics;
using SugarBags.Application.DuplicateDetection;
using SugarBags.Application.Vision;

namespace SugarBags.Eval;

/// <param name="Similarity">Cosine similarity, the stage 1 score.</param>
internal sealed record Candidate(GalleryBag Bag, double Similarity);

/// <param name="Stage1">All gallery bags by image similarity, best first.</param>
/// <param name="Check">The result of the whole pipeline.</param>
internal sealed record QueryResult(
    ProcessedPhoto Query, GalleryBag Expected, IReadOnlyList<Candidate> Stage1, DuplicateCheckResult Check)
{
    /// <summary>1-based position of the correct bag by image similarity alone.</summary>
    public int Stage1Rank => RankOf(Expected.ItemId);

    /// <summary>1-based position after verification; null when it did not reach the shortlist.</summary>
    public int? Stage2Rank => Stage2RankOf(Expected.ItemId);

    /// <summary>The correct bag in what the user would see, or null.</summary>
    public ScoredCandidate? Shown => Check.Candidates.FirstOrDefault(c => c.ItemId == Expected.ItemId);

    /// <summary>The correct bag in the shortlist, or null.</summary>
    public ScoredCandidate? Scored => Check.Shortlist.FirstOrDefault(c => c.ItemId == Expected.ItemId);

    /// <summary>Wrong bags the user would see as "very likely the same".</summary>
    public IEnumerable<ScoredCandidate> FalseHigh =>
        Check.Candidates.Where(c => c.Tier == ConfidenceTier.High && c.ItemId != Expected.ItemId);

    public int RankOf(Guid itemId) => 1 + Stage1.TakeWhile(c => c.Bag.ItemId != itemId).Count();

    public int? Stage2RankOf(Guid itemId)
    {
        for (var i = 0; i < Check.Shortlist.Count; i++)
        {
            if (Check.Shortlist[i].ItemId == itemId)
            {
                return i + 1;
            }
        }

        return null;
    }
}

internal sealed record DistractorResult(ProcessedPhoto Photo, Candidate Closest, DuplicateCheckResult Check);

/// <summary>A query for one bag of a look-alike pair, seen from the other bag.</summary>
internal sealed record TrickyResult(QueryResult Query, GalleryBag Twin)
{
    public bool TwinFirstStage1 => Query.RankOf(Twin.ItemId) < Query.Stage1Rank;

    public bool TwinFirstStage2 =>
        (Query.Stage2RankOf(Twin.ItemId) ?? int.MaxValue) < (Query.Stage2Rank ?? int.MaxValue);

    public bool TwinHigh => Query.FalseHigh.Any(c => c.ItemId == Twin.ItemId);
}

internal sealed record Distribution(int Count, double Min, double P25, double Median, double P75, double P95, double Max, double Mean)
{
    public static Distribution? Of(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        if (sorted.Length == 0)
        {
            return null;
        }

        return new Distribution(
            sorted.Length, sorted[0], Percentile(sorted, 0.25), Percentile(sorted, 0.5),
            Percentile(sorted, 0.75), Percentile(sorted, 0.95), sorted[^1], sorted.Average());
    }

    /// <summary>Linear interpolation between the closest values of a sorted array.</summary>
    public static double Percentile(double[] sorted, double share)
    {
        var position = share * (sorted.Length - 1);
        var low = (int)Math.Floor(position);
        var high = (int)Math.Ceiling(position);
        return sorted[low] + ((sorted[high] - sorted[low]) * (position - low));
    }
}

internal sealed record EvaluationResult(
    IReadOnlyList<QueryResult> Queries,
    IReadOnlyList<DistractorResult> Distractors,
    IReadOnlyList<TrickyResult> Tricky,
    IReadOnlyList<GalleryBag> Gallery,
    TimeSpan IndexingTime,
    TimeSpan LargeRetrievalTime)
{
    /// <summary>Collection size for the extrapolation of NFR-03.</summary>
    public const int LargeCollection = 10_000;

    public GalleryBag Bag(Guid itemId) => Gallery.First(g => g.ItemId == itemId);

    public static async Task<EvaluationResult> RunAsync(
        TestSet testSet,
        PhotoProcessor processor,
        Func<ICandidateRetriever, DuplicateDetectionPipeline> createPipeline,
        MarkedCorners marked,
        DuplicateDetectionOptions options,
        Action<string> progress)
    {
        var start = Stopwatch.GetTimestamp();
        progress($"Indexing {testSet.Gallery.Count} gallery photos...");
        var gallery = testSet.Gallery
            .Select((photo, i) => processor.Index(ItemId(i), photo, marked.Find(photo)))
            .ToList();
        var indexing = Stopwatch.GetElapsedTime(start);

        var retriever = new InMemoryCandidateRetriever(gallery);
        var pipeline = createPipeline(retriever);
        Task<DuplicateCheckResult> Check(Photo photo) => pipeline.CheckAsync(
            new DuplicateCheckRequest(File.ReadAllBytes(photo.Path), null, marked.Find(photo)));

        // The first check would otherwise also pay for one-time initialization.
        await Check(testSet.Queries[0]);

        progress($"Running {testSet.Queries.Count} queries...");
        var byPhotoId = gallery.ToDictionary(g => g.Picture.Photo.Id, StringComparer.OrdinalIgnoreCase);
        var byItemId = gallery.ToDictionary(g => g.ItemId);
        var queries = new List<QueryResult>();
        foreach (var photo in testSet.Queries)
        {
            var check = await Check(photo);
            var stage1 = retriever.Rank(check.Query!.Embedding)
                .Select(c => new Candidate(byItemId[c.ItemId], c.VisualSimilarity!.Value))
                .ToList();
            queries.Add(new QueryResult(
                processor.Describe(photo, check.Query.Prepared), byPhotoId[photo.Id], stage1, check));
        }

        progress($"Running {testSet.Distractors.Count} distractors...");
        var distractors = new List<DistractorResult>();
        foreach (var photo in testSet.Distractors)
        {
            var check = await Check(photo);
            var closest = retriever.Rank(check.Query!.Embedding).First();
            distractors.Add(new DistractorResult(
                processor.Describe(photo, check.Query.Prepared),
                new Candidate(byItemId[closest.ItemId], closest.VisualSimilarity!.Value),
                check));
        }

        // Both bags of a pair are checked against each other.
        var queryById = queries.ToDictionary(q => q.Query.Photo.Id, StringComparer.OrdinalIgnoreCase);
        var tricky = testSet.TrickyPairs
            .SelectMany(p => new[] { (Id: p.First, Twin: p.Second), (Id: p.Second, Twin: p.First) })
            .Where(p => queryById.ContainsKey(p.Id))
            .Select(p => new TrickyResult(queryById[p.Id], byPhotoId[p.Twin]))
            .ToList();

        progress($"Timing retrieval over {LargeCollection:N0} synthetic bags...");
        var large = await TimeLargeRetrievalAsync(gallery, options);

        return new EvaluationResult(queries, distractors, tricky, gallery, indexing, large);
    }

    /// <summary>Fixed ids, so that two runs order equal scores in the same way.</summary>
    private static Guid ItemId(int index) => new(index + 1, 0, 0, new byte[8]);

    /// <summary>
    /// Brute-force search over a large collection made of copies of the real embeddings, with as
    /// many embeddings per bag as the gallery has on average. The database will differ.
    /// </summary>
    private static async Task<TimeSpan> TimeLargeRetrievalAsync(
        IReadOnlyList<GalleryBag> gallery, DuplicateDetectionOptions options)
    {
        var large = Enumerable.Range(0, LargeCollection)
            .Select(i =>
            {
                var source = gallery[i % gallery.Count];
                return source with { ItemId = ItemId(i), Embeddings = source.Embeddings.Select(e => e.ToArray()).ToList() };
            })
            .ToList();
        var retriever = new InMemoryCandidateRetriever(large);
        var query = new CandidateQuery(gallery[0].Embeddings[0], null, options.VisualCandidates, options.TextCandidates);

        var times = new List<TimeSpan>();
        for (var i = 0; i < 11; i++)
        {
            var start = Stopwatch.GetTimestamp();
            await retriever.RetrieveAsync(query);
            times.Add(Stopwatch.GetElapsedTime(start));
        }

        return times.Order().ElementAt(times.Count / 2);
    }
}
