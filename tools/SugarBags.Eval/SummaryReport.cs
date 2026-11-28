using System.Globalization;
using System.Text;

namespace SugarBags.Eval;

/// <summary>The numbers, as Markdown; also printed to the console.</summary>
internal static class SummaryReport
{
    public const double Recall1Target = 0.85;
    public const double Recall5Target = 0.95;

    public static string Create(EvaluationResult result, EvalOptions options, int markedPhotos)
    {
        var text = new StringBuilder();
        void Line(FormattableString line) => text.AppendLine(line.ToString(CultureInfo.InvariantCulture));
        void Blank() => text.AppendLine();

        var photos = result.Gallery.Concat(result.Queries.Select(q => q.Query)).ToList();

        Line($"# Evaluation: retrieval accuracy (embeddings only)");
        Blank();
        Line($"- Date: {DateTime.Now:yyyy-MM-dd HH:mm}");
        Line($"- Model: {Path.GetFileName(options.ModelPath)}");
        Line($"- Cropping: {(options.Crop ? "automatic corner detection (colour separation)" : "off (--no-crop)")}");
        Line($"- Gallery: {result.Gallery.Count}, queries: {result.Queries.Count}, distractors: {result.Distractors.Count}");
        if (markedPhotos > 0)
        {
            Line($"- **Corners marked by hand for {markedPhotos} photos; these numbers do not measure automatic detection**");
        }

        if (options.Crop)
        {
            Line($"- Corners found in {photos.Count(p => p.CornersFound == true)} of {photos.Count} gallery and query photos (otherwise the whole photo is used; a found outline may still be wrong)");
        }

        Blank();
        Line($"## Recall");
        Blank();
        Line($"| Metric | Result | Target | Met |");
        Line($"|---|---|---|---|");
        foreach (var (top, target) in new[] { (1, Recall1Target), (5, Recall5Target) })
        {
            Line($"| Recall@{top} | **{result.Recall(top):P1}** ({result.Hits(top)}/{result.Queries.Count}) | ≥ {target:P0} | {(result.Recall(top) >= target ? "yes" : "**no**")} |");
        }

        if (options.Crop)
        {
            Blank();
            Line($"| Corners found in | Queries | Recall@1 | Recall@5 |");
            Line($"|---|---|---|---|");
            var groups = result.Queries.GroupBy(q => (
                Query: q.Query.CornersFound == true,
                Bag: q.Expected.Bag.CornersFound == true));
            foreach (var group in groups.OrderByDescending(g => g.Key.Query).ThenByDescending(g => g.Key.Bag))
            {
                var name = group.Key switch
                {
                    (true, true) => "both photos",
                    (true, false) => "query only",
                    (false, true) => "gallery only",
                    _ => "neither",
                };
                Line($"| {name} | {group.Count()} | {(double)group.Count(q => q.Rank == 1) / group.Count():P1} | {(double)group.Count(q => q.Rank <= 5) / group.Count():P1} |");
            }
        }

        Blank();
        Line($"## Similarity scores (cosine)");
        Blank();
        Line($"| Set | Count | Min | P25 | Median | P75 | P95 | Max | Mean |");
        Line($"|---|---|---|---|---|---|---|---|---|");
        var trueScores = result.Queries.Select(q => q.Expected.Score).ToList();
        var wrongScores = result.Queries.Select(q => q.BestWrongScore).ToList();
        var unknownScores = result.Distractors.Select(d => d.Top.Score).ToList();
        foreach (var (name, values) in new[]
        {
            ("True match", trueScores),
            ("Best wrong match", wrongScores),
            ("Distractor top-1", unknownScores),
        })
        {
            if (Distribution.Of(values) is { } d)
            {
                Line($"| {name} | {d.Count} | {d.Min:F3} | {d.P25:F3} | {d.Median:F3} | {d.P75:F3} | {d.P95:F3} | {d.Max:F3} | {d.Mean:F3} |");
            }
        }

        Blank();
        Line($"### Histogram");
        Blank();
        Line($"| Score | True match | Best wrong match | Distractor top-1 |");
        Line($"|---|---|---|---|");
        var all = trueScores.Concat(wrongScores).Concat(unknownScores).ToList();
        const double width = 0.05;
        for (var bin = (int)Math.Floor(all.Min() / width); bin <= (int)Math.Floor(all.Max() / width); bin++)
        {
            int Count(List<double> values) => values.Count(v => (int)Math.Floor(v / width) == bin);
            Line($"| {bin * width:F2} – {(bin + 1) * width:F2} | {Count(trueScores)} | {Count(wrongScores)} | {Count(unknownScores)} |");
        }

        if (unknownScores.Count > 0)
        {
            Blank();
            Line($"### Thresholds, if the score alone had to decide");
            Blank();
            Line($"| Threshold | True matches at or above | Distractors at or above |");
            Line($"|---|---|---|");
            foreach (var threshold in new[] { 0.3, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9 })
            {
                Line($"| {threshold:F2} | {(double)trueScores.Count(s => s >= threshold) / trueScores.Count:P1} | {(double)unknownScores.Count(s => s >= threshold) / unknownScores.Count:P1} |");
            }
        }

        if (result.Tricky.Count > 0)
        {
            var outranked = result.Tricky.Where(t => t.TwinFirst).ToList();
            Blank();
            Line($"## Tricky pairs");
            Blank();
            Line($"The look-alike outranks the correct bag in **{outranked.Count} of {result.Tricky.Count}** queries ({(double)outranked.Count / result.Tricky.Count:P1}).");
            if (outranked.Count > 0)
            {
                Blank();
                Line($"| Query | Look-alike | Rank of correct bag | Rank of look-alike |");
                Line($"|---|---|---|---|");
                foreach (var t in outranked)
                {
                    Line($"| {t.QueryId} | {t.TwinId} | {t.Rank} | {t.TwinRank} |");
                }
            }
        }

        var times = Distribution.Of(result.Queries.Select(q => q.Time.TotalMilliseconds))!;
        Blank();
        Line($"## Timing");
        Blank();
        Line($"- Per query (read, normalize, crop, embed, search): mean {times.Mean:F0} ms, median {times.Median:F0} ms, P95 {times.P95:F0} ms");
        Line($"- Indexing: {result.IndexingTime.TotalSeconds:F1} s in total, {result.IndexingTime.TotalMilliseconds / result.Gallery.Count:F0} ms per bag ({result.Gallery.Average(g => g.Embeddings.Count):F1} embeddings each)");

        var failures = result.Queries.Where(q => q.Rank > 1).ToList();
        Blank();
        Line($"## Failed queries (correct bag not ranked first): {failures.Count}");
        if (failures.Count > 0)
        {
            Blank();
            Line($"| Query | Rank | Score of correct bag | Ranked first | Its score |");
            Line($"|---|---|---|---|---|");
            foreach (var q in failures.OrderByDescending(q => q.Rank))
            {
                Line($"| {q.Query.Photo.Id} | {q.Rank} | {q.Expected.Score:F3} | {q.Ranking[0].Bag.Photo.Id} | {q.Ranking[0].Score:F3} |");
            }
        }

        return text.ToString();
    }
}
