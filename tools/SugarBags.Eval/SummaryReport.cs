using System.Globalization;
using System.Text;
using SugarBags.Application.DuplicateDetection;

namespace SugarBags.Eval;

/// <summary>The numbers, as Markdown; also printed to the console.</summary>
internal static class SummaryReport
{
    public const double Recall1Target = 0.85;
    public const double Recall5Target = 0.95;

    /// <summary>NFR-03.</summary>
    private const double CheckTimeTargetMs = 3000;

    public static string Create(
        EvaluationResult result, EvalOptions options, DuplicateDetectionOptions detection, Proposal proposal, int markedPhotos)
    {
        var text = new StringBuilder();
        void Line(FormattableString line) => text.AppendLine(line.ToString(CultureInfo.InvariantCulture));
        void Blank() => text.AppendLine();

        var photos = result.Gallery.Select(g => g.Picture).Concat(result.Queries.Select(q => q.Query)).ToList();
        var queries = result.Queries.Count;

        Line($"# Evaluation: retrieval and verification");
        Blank();
        Line($"- Date: {DateTime.Now:yyyy-MM-dd HH:mm}");
        Line($"- Model: {Path.GetFileName(options.ModelPath)}");
        Line($"- Cropping: {(options.Crop ? "automatic corner detection (colour separation)" : "off (--no-crop)")}");
        Line($"- Gallery: {result.Gallery.Count}, queries: {queries}, distractors: {result.Distractors.Count}");
        if (markedPhotos > 0)
        {
            Line($"- **Corners marked by hand for {markedPhotos} photos; these numbers do not measure automatic detection**");
        }

        if (options.Crop)
        {
            Line($"- Corners found in {photos.Count(p => p.CornersFound == true)} of {photos.Count} gallery and query photos (otherwise the whole photo is used; a found outline may still be wrong)");
        }

        Line($"- Settings: {Describe(detection)}");

        string Rate(int count, int total) =>
            total == 0 ? "—" : string.Create(CultureInfo.InvariantCulture, $"{(double)count / total:P1} ({count}/{total})");
        string Met(bool met) => met ? "yes" : "**no**";
        void Recall(string name, int stage1, int stage2, double target) => Line(
            $"| {name} | {Rate(stage1, queries)} | **{Rate(stage2, queries)}** | ≥ {target:P0} | {Met((double)stage2 / queries >= target)} |");
        void FalseRate(string name, int count, int total) => Line(
            $"| {name} | — | **{Rate(count, total)}** | < {Calibration.FalseHighLimit:P0} | {(total == 0 ? "—" : Met((double)count / total < Calibration.FalseHighLimit))} |");

        Blank();
        Line($"## Stage 1 only vs. stage 1+2");
        Blank();
        Line($"| Metric | Stage 1 (embeddings) | Stage 1+2 (with verification) | Target | Met |");
        Line($"|---|---|---|---|---|");
        Recall("Recall@1", result.Queries.Count(q => q.Stage1Rank == 1), result.Queries.Count(q => q.Stage2Rank == 1), Recall1Target);
        Recall("Recall@5", result.Queries.Count(q => q.Stage1Rank <= 5), result.Queries.Count(q => q.Stage2Rank <= 5), Recall5Target);
        FalseRate("False \"very likely the same\": distractors",
            result.Distractors.Count(d => d.Check.Candidates.Any(c => c.Tier == ConfidenceTier.High)), result.Distractors.Count);
        FalseRate("False \"very likely the same\": look-alike of a tricky pair",
            result.Tricky.Count(t => t.TwinHigh), result.Tricky.Count);
        FalseRate("False \"very likely the same\": any wrong bag, all queries",
            result.Queries.Count(q => q.FalseHigh.Any()), queries);
        Blank();
        Line($"Stage 1 has no confidence levels. Recall for stage 1+2 counts the ranking; whether the bag is also shown is listed below. {result.Queries.Count(q => q.Stage2Rank is null)} queries did not have the correct bag among the {detection.VisualCandidates} retrieved.");

        Blank();
        Line($"## What the user sees");
        Blank();
        Line($"| Level | Correct bag, queries | Best result, distractors |");
        Line($"|---|---|---|");
        foreach (var (tier, name) in new[]
        {
            (ConfidenceTier.High, "Very likely the same"),
            (ConfidenceTier.Medium, "Similar"),
            (ConfidenceTier.Low, "Weak match"),
        })
        {
            Line($"| {name} | {Rate(result.Queries.Count(q => q.Shown?.Tier == tier), queries)} | {Rate(result.Distractors.Count(d => d.Check.Candidates.Count > 0 && d.Check.Candidates.Max(c => c.Tier) == tier), result.Distractors.Count)} |");
        }

        Line($"| Not shown / nothing shown | {Rate(result.Queries.Count(q => q.Shown is null), queries)} | {Rate(result.Distractors.Count(d => d.Check.Candidates.Count == 0), result.Distractors.Count)} |");

        Blank();
        Line($"## Signals");
        Blank();
        Line($"| Signal | Set | Count | Min | P25 | Median | P75 | P95 | Max |");
        Line($"|---|---|---|---|---|---|---|---|---|");
        var found = result.Queries.Where(q => q.Scored is not null).ToList();
        var wrong = result.Queries.Select(q => q.Check.Shortlist.Where(c => c.ItemId != q.Expected.ItemId).ToList()).ToList();
        var unknown = result.Distractors.Select(d => d.Check.Shortlist).ToList();
        void Signal(string signal, string format, Func<ScoredCandidate, double> value)
        {
            foreach (var (set, values) in new[]
            {
                ("Correct bag", found.Select(q => value(q.Scored!))),
                ("Best wrong bag", wrong.Where(w => w.Count > 0).Select(w => w.Max(value))),
                ("Best for a distractor", unknown.Where(u => u.Count > 0).Select(u => u.Max(value))),
            })
            {
                if (Distribution.Of(values) is { } d)
                {
                    string F(double v) => v.ToString(format, CultureInfo.InvariantCulture);
                    Line($"| {signal} | {set} | {d.Count} | {F(d.Min)} | {F(d.P25)} | {F(d.Median)} | {F(d.P75)} | {F(d.P95)} | {F(d.Max)} |");
                }
            }
        }

        Signal("Cosine similarity", "F3", c => c.Signals.VisualSimilarity ?? 0);
        Signal("Inliers", "F0", c => c.Signals.Inliers ?? 0);
        Signal("Fused score", "F3", c => c.Score);

        if (result.Tricky.Count > 0)
        {
            Blank();
            Line($"## Tricky pairs");
            Blank();
            Line($"The look-alike outranks the correct bag in {result.Tricky.Count(t => t.TwinFirstStage1)} of {result.Tricky.Count} queries with stage 1, and in {result.Tricky.Count(t => t.TwinFirstStage2)} with stage 1+2.");
            var notable = result.Tricky.Where(t => t.TwinFirstStage2 || t.TwinHigh).ToList();
            if (notable.Count > 0)
            {
                Blank();
                Line($"| Query | Look-alike | Rank of correct bag | Rank of look-alike | Inliers of correct bag | Inliers of look-alike | Look-alike \"very likely\" |");
                Line($"|---|---|---|---|---|---|---|");
                foreach (var t in notable)
                {
                    var twin = t.Query.Check.Shortlist.FirstOrDefault(c => c.ItemId == t.Twin.ItemId);
                    Line($"| {t.Query.Query.Photo.Id} | {t.Twin.Picture.Photo.Id} | {Position(t.Query.Stage2Rank)} | {Position(t.Query.Stage2RankOf(t.Twin.ItemId))} | {t.Query.Scored?.Signals.Inliers} | {twin?.Signals.Inliers} | {(t.TwinHigh ? "yes" : "no")} |");
                }
            }
        }

        Timing(text, result, detection);
        ProposalSection(text, result, proposal);

        var failures = result.Queries.Where(q => q.Stage2Rank != 1).ToList();
        Blank();
        Line($"## Failed queries (stage 1+2 does not rank the correct bag first): {failures.Count}");
        if (failures.Count > 0)
        {
            Blank();
            Line($"| Query | Rank, stage 1 | Rank, stage 1+2 | Inliers of correct bag | Ranked first | Its inliers |");
            Line($"|---|---|---|---|---|---|");
            foreach (var q in failures.OrderByDescending(q => q.Stage2Rank ?? int.MaxValue))
            {
                var first = q.Check.Shortlist[0];
                Line($"| {q.Query.Photo.Id} | {q.Stage1Rank} | {Position(q.Stage2Rank)} | {q.Scored?.Signals.Inliers} | {result.Bag(first.ItemId).Picture.Photo.Id} | {first.Signals.Inliers} |");
            }
        }

        return text.ToString();
    }

    public static string Position(int? rank) => rank?.ToString(CultureInfo.InvariantCulture) ?? "not retrieved";

    private static string Describe(DuplicateDetectionOptions o) => string.Create(
        CultureInfo.InvariantCulture,
        $"score = {o.VisualWeight:0.00}·visual + {o.GeometricWeight:0.00}·geometric + {o.TextWeight:0.00}·text; visual = cosine rescaled from {o.VisualFloor:0.##}–{o.VisualCeiling:0.##}; geometric = min(inliers/{o.GeometricSaturationInliers}, 1); very likely: inliers ≥ {o.HighInliers} or score ≥ {o.HighScore:0.00}; similar ≥ {o.MediumScore:0.00}; weak ≥ {o.LowScore:0.00}");

    private static void Timing(StringBuilder text, EvaluationResult result, DuplicateDetectionOptions detection)
    {
        void Line(FormattableString line) => text.AppendLine(line.ToString(CultureInfo.InvariantCulture));
        var checks = result.Queries.Select(q => q.Check.Timings).ToList();
        var verified = checks.Where(t => t.VerifiedCandidates > 0).ToList();
        void Row(string name, IEnumerable<double> values)
        {
            var d = Distribution.Of(values)!;
            Line($"| {name} | {d.Mean:F0} | {d.Median:F0} | {d.P95:F0} |");
        }

        text.AppendLine();
        Line($"## Timing");
        text.AppendLine();
        Line($"Measured on this computer ({Environment.ProcessorCount} logical processors), per query, in ms.");
        text.AppendLine();
        Line($"| Part | Mean | Median | P95 |");
        Line($"|---|---|---|---|");
        Row("Normalize, crop, embed", checks.Select(t => t.Preparation.TotalMilliseconds));
        Row("Retrieval", checks.Select(t => t.Retrieval.TotalMilliseconds));
        Row("Features of the query photo", checks.Select(t => t.Extraction.TotalMilliseconds));
        Row("Verification of the shortlist", checks.Select(t => t.Verification.TotalMilliseconds));
        Row("Whole check", checks.Select(t => t.Total.TotalMilliseconds));

        var perCandidate = Distribution.Of(verified.Select(t => t.Verification.TotalMilliseconds / t.VerifiedCandidates))!;
        Line($"");
        Line($"- Verification per candidate: mean {perCandidate.Mean:F1} ms, P95 {perCandidate.P95:F1} ms ({verified.Average(t => t.VerifiedCandidates):F0} candidates per query)");

        // With more items only retrieval grows; the shortlist stays at the configured size.
        var estimate = Distribution.Of(verified.Select(t =>
            t.Preparation.TotalMilliseconds
            + result.LargeRetrievalTime.TotalMilliseconds
            + t.Extraction.TotalMilliseconds
            + (t.Verification.TotalMilliseconds / t.VerifiedCandidates * detection.VisualCandidates)))!;
        Line($"- **Extrapolated check with {EvaluationResult.LargeCollection:N0} items:** median {estimate.Median:F0} ms, P95 **{estimate.P95:F0} ms** (target ≤ {CheckTimeTargetMs:F0} ms: {(estimate.P95 <= CheckTimeTargetMs ? "met" : "**not met**")}). Retrieval in memory takes {result.LargeRetrievalTime.TotalMilliseconds:F0} ms; database queries, loading keypoint files and the server's slower processors are not included.");
        Line($"- Indexing: {result.IndexingTime.TotalSeconds:F1} s in total, {result.IndexingTime.TotalMilliseconds / result.Gallery.Count:F0} ms per bag ({result.Gallery.Average(g => g.Embeddings.Count):F1} embeddings each)");
        Line($"- Keypoint file: {result.Gallery.Average(g => g.Features.Serialize().Length) / 1024:F0} KB per photo on average ({result.Gallery.Average(g => g.Features.Count):F0} keypoints)");
    }

    private static void ProposalSection(StringBuilder text, EvaluationResult result, Proposal proposal)
    {
        void Line(FormattableString line) => text.AppendLine(line.ToString(CultureInfo.InvariantCulture));
        var p = proposal.Performance;
        var queries = result.Queries.Count;

        text.AppendLine();
        Line($"## Proposed weights and thresholds");
        text.AppendLine();
        Line($"Fitted to the signals of this run. The score formula of architecture §2.2 is kept unless another ranks at least {Calibration.ClearGain} more queries correctly. \"Very likely the same\" catches as many correct bags as possible while the false rates for distractors and tricky pairs stay below {Calibration.FalseHighLimit:P0}. \"Weak match\" stays at its starting value if {Calibration.ShownShare:P0} of the retrieved correct bags reach it. The numbers are optimistic, because they are measured on the same photos they were fitted to. The text weight and the name-only threshold are not fitted (the test set has no names).");
        text.AppendLine();
        Line($"- {Describe(proposal.Options)}");
        text.AppendLine();
        Line($"| With the proposed settings | Result |");
        Line($"|---|---|");
        Line($"| Recall@1 / Recall@5 | {(double)p.Recall1 / queries:P1} / {(double)p.Recall5 / queries:P1} |");
        Line($"| Correct bag shown | {p.TrueShown}/{queries} |");
        Line($"| Correct bag \"very likely the same\" | {p.TrueHigh}/{queries} |");
        Line($"| False \"very likely\": distractors | {p.FalseHighDistractors}/{result.Distractors.Count} |");
        Line($"| False \"very likely\": tricky look-alike | {p.FalseHighTricky}/{result.Tricky.Count} |");
        Line($"| False \"very likely\": any wrong bag | {p.FalseHighQueries}/{queries} |");
        Line($"| Distractors with any result shown | {p.DistractorsShown}/{result.Distractors.Count} |");
    }
}
