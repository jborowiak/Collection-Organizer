namespace SugarBags.Domain;

/// <summary>An item that a duplicate check suggested.</summary>
public sealed class CheckCandidate
{
    public Guid CheckId { get; set; }

    public DuplicateCheck? Check { get; set; }

    public Guid ItemId { get; set; }

    public Item? Item { get; set; }

    /// <summary>1 is the best match.</summary>
    public int Rank { get; set; }

    /// <summary>Null for a match by name only.</summary>
    public double? VisualScore { get; set; }

    public int? Inliers { get; set; }

    public double TextScore { get; set; }

    public double FinalScore { get; set; }

    public MatchMode MatchMode { get; set; }
}
