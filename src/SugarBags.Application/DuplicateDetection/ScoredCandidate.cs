namespace SugarBags.Application.DuplicateDetection;

/// <summary>How a query and a candidate were compared (architecture §2.4).</summary>
public enum MatchMode
{
    Visual,
    NameOnly,
}

/// <summary>Ordered from weakest to strongest.</summary>
public enum ConfidenceTier
{
    Hidden,

    /// <summary>"Weak match".</summary>
    Low,

    /// <summary>"Similar".</summary>
    Medium,

    /// <summary>"Very likely the same".</summary>
    High,
}

/// <summary>What is known about one candidate.</summary>
/// <param name="VisualSimilarity">Best cosine similarity; null when either side has no photo.</param>
/// <param name="Inliers">Best inlier count over the candidate's photos; null when not verified.</param>
/// <param name="TextSimilarity">Name similarity 0..1; 0 when no name was entered.</param>
public sealed record CandidateSignals(Guid ItemId, double? VisualSimilarity, int? Inliers, double TextSimilarity);

public sealed record ScoredCandidate(CandidateSignals Signals, MatchMode Mode, double Score, ConfidenceTier Tier)
{
    public Guid ItemId => Signals.ItemId;
}
