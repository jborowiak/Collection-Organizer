using SugarBags.Application.Catalog;
using SugarBags.Domain;

namespace SugarBags.Application.DuplicateDetection;

/// <summary>An existing item that may be the same bag.</summary>
/// <param name="Rank">1 is the best match.</param>
/// <param name="Score">0..1.</param>
/// <param name="ThumbnailUrl">Null when the item has no indexed photo.</param>
public sealed record MatchedItem(
    Guid ItemId, string Name, int Rank, ConfidenceTier Tier, MatchMode MatchMode, double Score, Uri? ThumbnailUrl);

/// <param name="Candidates">Best first, at most ten; empty when nothing similar was found.</param>
public sealed record CheckResult(Guid CheckId, IReadOnlyList<MatchedItem> Candidates);

public enum DecisionOutcome
{
    Saved,
    CheckNotFound,
    ItemNotFound,
}

/// <summary>"Check if I already have it" for the current user's collection (architecture §5.1).</summary>
public interface IDuplicateCheckService
{
    /// <summary>Runs a check by photo, name or both, and records it.</summary>
    /// <exception cref="ArgumentException">Neither a photo nor a name was given.</exception>
    /// <exception cref="Vision.UnusablePhotoException">The photo cannot be used.</exception>
    Task<CheckResult> CheckAsync(NewPhoto? photo, string? name, CancellationToken cancellationToken = default);

    /// <summary>The same search without recording anything (FR-15).</summary>
    /// <exception cref="Vision.UnusablePhotoException">The photo cannot be used.</exception>
    Task<IReadOnlyList<MatchedItem>> SearchByPhotoAsync(NewPhoto photo, CancellationToken cancellationToken = default);

    /// <summary>Records what the user decided (FR-26, FR-30).</summary>
    /// <param name="itemId">For a duplicate, the existing item, if the user picked one.</param>
    Task<DecisionOutcome> DecideAsync(
        Guid checkId, CheckDecision decision, Guid? itemId, CancellationToken cancellationToken = default);
}
