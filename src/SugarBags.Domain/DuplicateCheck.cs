namespace SugarBags.Domain;

/// <summary>One run of "check if I already have it", kept for later tuning.</summary>
public sealed class DuplicateCheck
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid CollectionId { get; set; }

    public Collection? Collection { get; set; }

    public string? QueryBlob { get; set; }

    public string? QueryName { get; set; }

    /// <summary>Corners the user set on the query photo, used again if it becomes an item's photo.</summary>
    public double[]? QueryCorners { get; set; }

    public CheckDecision? Decision { get; set; }

    /// <summary>The existing item (duplicate) or the item created from this check (new).</summary>
    public Guid? ResultItemId { get; set; }

    public Item? ResultItem { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<CheckCandidate> Candidates { get; } = [];
}
