using SugarBags.Application.DuplicateDetection;

namespace SugarBags.Eval;

/// <summary>How a set of options performs on the signals measured in this run.</summary>
/// <param name="Recall1">Queries whose correct bag is ranked first.</param>
/// <param name="TrueHigh">Queries whose correct bag is "very likely the same".</param>
/// <param name="TrueShown">Queries whose correct bag is in the results shown.</param>
/// <param name="FalseHighDistractors">Distractors with any bag "very likely the same".</param>
/// <param name="FalseHighTricky">Tricky queries whose look-alike is "very likely the same".</param>
/// <param name="FalseHighQueries">Queries with any wrong bag "very likely the same".</param>
/// <param name="DistractorsShown">Distractors for which any result is shown.</param>
internal sealed record Performance(
    int Recall1, int Recall5, int TrueHigh, int TrueShown,
    int FalseHighDistractors, int FalseHighTricky, int FalseHighQueries, int DistractorsShown);

internal sealed record Proposal(DuplicateDetectionOptions Options, Performance Performance);

/// <summary>
/// Proposes weights and thresholds from the measured signals (plan step 7). Only the signals are
/// reused; no photo is processed again. The architecture's starting values (§2.2) are kept unless
/// the data clearly call for others, because a small test set is easy to overfit. There are no
/// names in it, so the text weight and the name-only threshold are never changed.
/// </summary>
internal static class Calibration
{
    /// <summary>The false "very likely the same" rate has to stay below this (requirements §7).</summary>
    public const double FalseHighLimit = 0.05;

    /// <summary>The weak-match limit is lowered only if fewer of the correct bags would be shown.</summary>
    public const double ShownShare = 0.95;

    /// <summary>A different score formula must rank this many more queries correctly.</summary>
    public const int ClearGain = 2;

    public static Proposal Propose(EvaluationResult result)
    {
        // The architecture's starting point (§2.2); among equally good settings the closest wins.
        var start = new DuplicateDetectionOptions
        {
            VisualWeight = 0.45,
            GeometricWeight = 0.45,
            TextWeight = 0.10,
            VisualFloor = 0,
            GeometricSaturationInliers = 50,
            MediumScore = 0.60,
            LowScore = 0.45,
        };

        var scalings =
            from floor in new[] { 0.0, 0.2, 0.4, 0.5 }
            from saturation in new[] { 15, 20, 30, 50, 80 }
            from step in Enumerable.Range(6, 9)
            let visual = step * 0.05
            select new DuplicateDetectionOptions
            {
                VisualWeight = Math.Round(visual, 2),
                GeometricWeight = Math.Round(1 - start.TextWeight - visual, 2),
                TextWeight = start.TextWeight,
                VisualFloor = floor,
                GeometricSaturationInliers = saturation,
            };

        // 1. The score formula, judged by ranking: Recall@1, then Recall@5.
        var baseline = Measure(result, start);
        var best = scalings
            .Select(o => (Options: o, Result: Measure(result, o)))
            .OrderByDescending(r => r.Result.Recall1)
            .ThenByDescending(r => r.Result.Recall5)
            .ThenBy(r => Distance(r.Options, start))
            .First();
        var clearlyBetter = best.Result.Recall1 - baseline.Recall1 >= ClearGain
            || (best.Result.Recall1 >= baseline.Recall1 && best.Result.Recall5 - baseline.Recall5 >= ClearGain);

        // 2. The limits of the confidence levels for that formula.
        var options = WithThresholds(result, clearlyBetter ? best.Options : start);
        return new Proposal(options, Measure(result, options));
    }

    public static Performance Measure(EvaluationResult result, DuplicateDetectionOptions options)
    {
        var fusion = new ScoreFusion(options);
        IReadOnlyList<ScoredCandidate> Rank(DuplicateCheckResult check) =>
            fusion.Rank(check.Shortlist.Select(c => c.Signals));
        List<ScoredCandidate> Shown(IReadOnlyList<ScoredCandidate> ranked) =>
            ranked.Where(c => c.Tier != ConfidenceTier.Hidden).Take(options.MaxResults).ToList();

        var queries = result.Queries.ToDictionary(q => q, q => Rank(q.Check));
        var distractors = result.Distractors.Select(d => Shown(Rank(d.Check))).ToList();

        int Count(Func<QueryResult, IReadOnlyList<ScoredCandidate>, bool> test) =>
            queries.Count(q => test(q.Key, q.Value));

        return new Performance(
            Count((q, r) => r.Take(1).Any(c => c.ItemId == q.Expected.ItemId)),
            Count((q, r) => r.Take(5).Any(c => c.ItemId == q.Expected.ItemId)),
            Count((q, r) => Shown(r).Any(c => c.ItemId == q.Expected.ItemId && c.Tier == ConfidenceTier.High)),
            Count((q, r) => Shown(r).Any(c => c.ItemId == q.Expected.ItemId)),
            distractors.Count(r => r.Any(c => c.Tier == ConfidenceTier.High)),
            result.Tricky.Count(t => Shown(queries[t.Query])
                .Any(c => c.ItemId == t.Twin.ItemId && c.Tier == ConfidenceTier.High)),
            Count((q, r) => Shown(r).Any(c => c.ItemId != q.Expected.ItemId && c.Tier == ConfidenceTier.High)),
            distractors.Count(r => r.Count > 0));
    }

    /// <summary>
    /// "Very likely the same": the pair of limits that catches the most correct bags while the
    /// false rates for distractors and for tricky pairs stay below <see cref="FalseHighLimit"/>
    /// (requirements §7); of equal pairs, the strictest. "Weak" keeps its starting value as long
    /// as <see cref="ShownShare"/> of the retrieved correct bags reach it. "Similar" keeps its
    /// starting value if it fits between the other two.
    /// </summary>
    private static DuplicateDetectionOptions WithThresholds(EvaluationResult result, DuplicateDetectionOptions scaling)
    {
        var fusion = new ScoreFusion(scaling);

        // A bag is "very likely the same" when either value reaches its limit, so for a group of
        // wrong bags only the highest inlier count and the highest score matter.
        (int Inliers, double Score) Highest(IEnumerable<ScoredCandidate> candidates)
        {
            var list = candidates.Select(c => fusion.Score(c.Signals)).ToList();
            return list.Count == 0
                ? (-1, -1)
                : (list.Max(c => c.Signals.Inliers ?? 0), list.Max(c => c.Score));
        }

        var correct = result.Queries
            .Where(q => q.Scored is not null)
            .Select(q => fusion.Score(q.Scored!.Signals))
            .Select(c => (Inliers: c.Signals.Inliers ?? 0, c.Score))
            .ToList();
        var falseGroups = new[]
        {
            (Cases: result.Distractors.Select(d => Highest(d.Check.Shortlist)).ToList(),
                Total: result.Distractors.Count),
            (Cases: result.Tricky.Select(t => Highest(t.Query.Check.Shortlist.Where(c => c.ItemId == t.Twin.ItemId))).ToList(),
                Total: result.Tricky.Count),
        };

        var (bestCaught, bestInliers, bestScore) = (-1, 0, 0.0);
        for (var inliers = 8; inliers <= 150; inliers++)
        {
            for (var percent = 40; percent <= 101; percent++)
            {
                var score = percent / 100.0;
                bool High((int Inliers, double Score) c) => c.Inliers >= inliers || c.Score >= score;
                if (falseGroups.Any(g => g.Total > 0 && (double)g.Cases.Count(High) / g.Total >= FalseHighLimit))
                {
                    continue;
                }

                // The loops go from lenient to strict, so ">=" keeps the strictest of equals.
                var caught = correct.Count(High);
                if (caught >= bestCaught)
                {
                    (bestCaught, bestInliers, bestScore) = (caught, inliers, score);
                }
            }
        }

        var scores = correct.Select(c => c.Score).Order().ToArray();
        double Floor(double share) =>
            scores.Length == 0 ? 0 : Math.Floor(Distribution.Percentile(scores, 1 - share) * 100) / 100;
        var low = Math.Min(Math.Min(scaling.LowScore, Floor(ShownShare)), bestScore);

        return new DuplicateDetectionOptions
        {
            VisualWeight = scaling.VisualWeight,
            GeometricWeight = scaling.GeometricWeight,
            TextWeight = scaling.TextWeight,
            VisualFloor = scaling.VisualFloor,
            GeometricSaturationInliers = scaling.GeometricSaturationInliers,
            HighInliers = bestInliers,
            HighScore = bestScore,
            MediumScore = Math.Clamp(scaling.MediumScore, low, bestScore),
            LowScore = low,
        };
    }

    private static double Distance(DuplicateDetectionOptions a, DuplicateDetectionOptions b) =>
        Math.Abs(a.VisualWeight - b.VisualWeight)
        + Math.Abs(a.VisualFloor - b.VisualFloor)
        + (Math.Abs(a.GeometricSaturationInliers - b.GeometricSaturationInliers) / 100.0);
}
