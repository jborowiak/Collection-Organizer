namespace SugarBags.Application.DuplicateDetection;

/// <summary>
/// Weights, thresholds and limits of the duplicate check (architecture §2.2 and §2.4). The
/// "very likely" limits come from the evaluation tool's proposal on the first test set; the other
/// values are the architecture's starting values.
/// </summary>
public sealed class DuplicateDetectionOptions
{
    /// <summary>Items retrieved by image similarity.</summary>
    public int VisualCandidates { get; set; } = 50;

    /// <summary>Items retrieved by name similarity.</summary>
    public int TextCandidates { get; set; } = 20;

    /// <summary>Candidates shown to the user.</summary>
    public int MaxResults { get; set; } = 10;

    public double VisualWeight { get; set; } = 0.45;

    public double GeometricWeight { get; set; } = 0.45;

    public double TextWeight { get; set; } = 0.10;

    /// <summary>Cosine similarity that counts as 0 in the visual signal.</summary>
    public double VisualFloor { get; set; }

    /// <summary>Cosine similarity that counts as 1 in the visual signal.</summary>
    public double VisualCeiling { get; set; } = 1.0;

    /// <summary>Inlier count at which the geometric signal reaches 1.</summary>
    public int GeometricSaturationInliers { get; set; } = 50;

    /// <summary>Inliers from which a visual match counts as geometrically confirmed (used for ties).</summary>
    public int ConfirmingInliers { get; set; } = 10;

    /// <summary>"Very likely the same" from this many inliers, whatever the score.</summary>
    public int HighInliers { get; set; } = 144;

    /// <summary>"Very likely the same" from this score.</summary>
    public double HighScore { get; set; } = 0.86;

    /// <summary>"Similar" from this score.</summary>
    public double MediumScore { get; set; } = 0.60;

    /// <summary>"Weak match" from this score; visual matches below it are not shown.</summary>
    public double LowScore { get; set; } = 0.45;

    /// <summary>Name-only matches below this score are not shown.</summary>
    public double NameOnlyMinScore { get; set; } = 0.35;
}
