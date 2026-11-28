using SugarBags.Domain;

namespace SugarBags.Application.DuplicateDetection;

/// <summary>Stage 3 (architecture §2.2) with the matching modes of §2.4.</summary>
public sealed class ScoreFusion
{
    /// <summary>Scores that agree to this many decimals count as equal.</summary>
    private const int ScoreDecimals = 6;

    private readonly DuplicateDetectionOptions _options;

    public ScoreFusion(DuplicateDetectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.VisualCeiling <= options.VisualFloor || options.GeometricSaturationInliers <= 0)
        {
            throw new ArgumentException("The score scaling options are inconsistent.", nameof(options));
        }

        _options = options;
    }

    /// <summary>
    /// A candidate with a visual similarity is a visual match; otherwise only the name counts.
    /// </summary>
    public ScoredCandidate Score(CandidateSignals signals)
    {
        ArgumentNullException.ThrowIfNull(signals);
        var text = Math.Clamp(signals.TextSimilarity, 0, 1);

        if (signals.VisualSimilarity is not { } similarity)
        {
            return new ScoredCandidate(signals, MatchMode.NameOnly, text, NameOnlyTier(text));
        }

        var visual = Math.Clamp(
            (similarity - _options.VisualFloor) / (_options.VisualCeiling - _options.VisualFloor), 0, 1);
        var inliers = signals.Inliers ?? 0;
        var geometric = Math.Min((double)inliers / _options.GeometricSaturationInliers, 1.0);
        var score = (_options.VisualWeight * visual)
            + (_options.GeometricWeight * geometric)
            + (_options.TextWeight * text);

        return new ScoredCandidate(signals, MatchMode.Visual, score, VisualTier(score, inliers));
    }

    /// <summary>
    /// Scores the candidates and orders them best first. At equal scores, geometrically confirmed
    /// visual matches come first. Hidden candidates are included.
    /// </summary>
    public IReadOnlyList<ScoredCandidate> Rank(IEnumerable<CandidateSignals> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        return candidates
            .Select(Score)
            .OrderByDescending(c => Math.Round(c.Score, ScoreDecimals))
            .ThenByDescending(IsGeometricallyConfirmed)
            .ThenByDescending(c => c.Signals.VisualSimilarity ?? 0)
            .ThenBy(c => c.ItemId)
            .ToList();
    }

    private bool IsGeometricallyConfirmed(ScoredCandidate candidate) =>
        candidate.Mode == MatchMode.Visual && candidate.Signals.Inliers >= _options.ConfirmingInliers;

    private ConfidenceTier VisualTier(double score, int inliers)
    {
        if (inliers >= _options.HighInliers || score >= _options.HighScore)
        {
            return ConfidenceTier.High;
        }

        if (score >= _options.MediumScore)
        {
            return ConfidenceTier.Medium;
        }

        return score >= _options.LowScore ? ConfidenceTier.Low : ConfidenceTier.Hidden;
    }

    /// <summary>A name alone cannot prove that the design is identical, so never High.</summary>
    private ConfidenceTier NameOnlyTier(double score)
    {
        if (score < _options.NameOnlyMinScore)
        {
            return ConfidenceTier.Hidden;
        }

        return score >= _options.MediumScore ? ConfidenceTier.Medium : ConfidenceTier.Low;
    }
}
