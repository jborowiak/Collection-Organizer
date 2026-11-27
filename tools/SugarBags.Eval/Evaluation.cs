namespace SugarBags.Eval;

internal sealed record Candidate(ProcessedPhoto Bag, double Score);

/// <param name="Ranking">All gallery bags, best first.</param>
internal sealed record QueryResult(ProcessedPhoto Query, IReadOnlyList<Candidate> Ranking, TimeSpan Time)
{
    /// <summary>1-based position of the correct bag.</summary>
    public int Rank { get; } = 1 + Ranking.TakeWhile(c => !Same(c.Bag.Photo.Id, Query.Photo.Id)).Count();

    public Candidate Expected => Ranking[Rank - 1];

    public double BestWrongScore => Ranking.First(c => !Same(c.Bag.Photo.Id, Query.Photo.Id)).Score;

    public int RankOf(string id) => 1 + Ranking.TakeWhile(c => !Same(c.Bag.Photo.Id, id)).Count();

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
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

    /// <summary>Linear interpolation between the closest values.</summary>
    private static double Percentile(double[] sorted, double share)
    {
        var position = share * (sorted.Length - 1);
        var low = (int)Math.Floor(position);
        var high = (int)Math.Ceiling(position);
        return sorted[low] + ((sorted[high] - sorted[low]) * (position - low));
    }
}

/// <param name="TwinFirst">True when the look-alike is ranked above the correct bag.</param>
internal sealed record TrickyResult(string QueryId, string TwinId, int Rank, int TwinRank, bool TwinFirst);

internal static class Search
{
    /// <summary>Brute-force cosine search; a bag scores as its best rotation variant.</summary>
    public static IReadOnlyList<Candidate> Rank(float[] query, IReadOnlyList<ProcessedPhoto> gallery) =>
        gallery
            .Select(bag => new Candidate(bag, bag.Embeddings.Max(e => Cosine(query, e))))
            .OrderByDescending(c => c.Score)
            .ToList();

    /// <summary>The embeddings have length 1, so the dot product is the cosine.</summary>
    private static double Cosine(float[] a, float[] b)
    {
        double sum = 0;
        for (var i = 0; i < a.Length; i++)
        {
            sum += a[i] * b[i];
        }

        return sum;
    }
}

internal sealed record EvaluationResult(
    IReadOnlyList<QueryResult> Queries,
    IReadOnlyList<(ProcessedPhoto Photo, Candidate Top)> Distractors,
    IReadOnlyList<TrickyResult> Tricky,
    IReadOnlyList<ProcessedPhoto> Gallery,
    TimeSpan IndexingTime)
{
    public int Hits(int top) => Queries.Count(q => q.Rank <= top);

    public double Recall(int top) => (double)Hits(top) / Queries.Count;

    public static EvaluationResult Run(TestSet testSet, PhotoProcessor processor, Action<string> progress)
    {
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        progress($"Indexing {testSet.Gallery.Count} gallery photos...");
        var gallery = testSet.Gallery.Select(processor.Index).ToList();
        var indexing = System.Diagnostics.Stopwatch.GetElapsedTime(start);

        // The first query would otherwise also pay for one-time initialization.
        processor.Query(testSet.Queries[0], out _);

        progress($"Running {testSet.Queries.Count} queries...");
        var queries = new List<QueryResult>();
        foreach (var photo in testSet.Queries)
        {
            var processed = processor.Query(photo, out var preparation);
            var searchStart = System.Diagnostics.Stopwatch.GetTimestamp();
            var ranking = Search.Rank(processed.Embeddings[0], gallery);
            var time = preparation + System.Diagnostics.Stopwatch.GetElapsedTime(searchStart);
            queries.Add(new QueryResult(processed, ranking, time));
        }

        progress($"Running {testSet.Distractors.Count} distractors...");
        var distractors = testSet.Distractors
            .Select(photo =>
            {
                var processed = processor.Query(photo, out _);
                return (processed, Search.Rank(processed.Embeddings[0], gallery)[0]);
            })
            .ToList();

        // Both bags of a pair are checked against each other.
        var byId = queries.ToDictionary(q => q.Query.Photo.Id, StringComparer.OrdinalIgnoreCase);
        var tricky = testSet.TrickyPairs
            .SelectMany(p => new[] { (Id: p.First, Twin: p.Second), (Id: p.Second, Twin: p.First) })
            .Where(p => byId.ContainsKey(p.Id))
            .Select(p =>
            {
                var query = byId[p.Id];
                var twinRank = query.RankOf(p.Twin);
                return new TrickyResult(p.Id, p.Twin, query.Rank, twinRank, twinRank < query.Rank);
            })
            .ToList();

        return new EvaluationResult(queries, distractors, tricky, gallery, indexing);
    }
}
