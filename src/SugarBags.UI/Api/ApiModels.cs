namespace SugarBags.UI.Api;

// The client's own copies of what the API sends (architecture §7). The UI does not reference the
// server projects, so that it can run in a browser or a native app alike.

/// <summary>Answer of <c>GET /api/stats</c>.</summary>
public sealed record CollectionStats(int ItemCount, int ItemsWithPhotos, double ShareWithPhotos);

public enum PhotoSide
{
    Front,
    Back,
    Other,
}

public enum IndexStatus
{
    Pending,
    Indexed,
    Failed,
}

public enum ItemSort
{
    /// <summary>Most recently added first.</summary>
    Newest,
    Oldest,
    Name,
}

/// <param name="Name">Part of a name; case and accents do not matter.</param>
/// <param name="WithoutPhotoOnly">Only items that have no photo yet (FR-16).</param>
/// <param name="Country">A country code, <see cref="NoCountry"/> for items without one, or null for all.</param>
/// <param name="Page">1 is the first page.</param>
public sealed record ItemQuery(
    string? Name, bool WithoutPhotoOnly, ItemSort Sort, int Page, int PageSize = ItemQuery.DefaultPageSize, string? Country = null)
{
    public const string NoCountry = "none";
    public const int DefaultPageSize = 60;
}

/// <param name="ThumbnailUrl">Null when there is no photo, or none has been processed yet.</param>
public sealed record ItemSummary(Guid Id, string Name, DateTimeOffset CreatedAt, int PhotoCount, Uri? ThumbnailUrl);

/// <param name="Code">Null for the items without a country.</param>
public sealed record CountryCount(string? Code, int Count);

/// <param name="Total">Matching items on all pages.</param>
public sealed record ItemPage(IReadOnlyList<ItemSummary> Items, int Total, int Page, int PageSize);

/// <param name="NormalizedUrl">Null until the photo is processed, like the thumbnail.</param>
public sealed record PhotoDetails(
    Guid Id, PhotoSide? Side, IndexStatus Status, DateTimeOffset CreatedAt,
    Uri OriginalUrl, Uri? NormalizedUrl, Uri? ThumbnailUrl, Uri? UprightUrl = null);

/// <param name="Photos">Front side first, then back, then the others, oldest first.</param>
public sealed record ItemDetails(
    Guid Id,
    string Name,
    string? Description,
    string? CountryCode,
    string? City,
    int? YearAcquired,
    string? Tags,
    string? From,
    DateTimeOffset CreatedAt,
    IReadOnlyList<PhotoDetails> Photos);

/// <summary>A photo file to send, e.g. from <see cref="Camera.ICameraService"/>.</summary>
/// <param name="Corners">Eight shares (0..1): x and y of four points, clockwise from the top left; null to let the server find them.</param>
public sealed record PhotoUpload(byte[] Content, string ContentType, IReadOnlyList<double>? Corners = null);

/// <param name="Found">False when no bag was found; the corners are then those of the whole photo.</param>
/// <param name="Corners">Eight shares (0..1): x and y of four points, clockwise from the top left.</param>
public sealed record DetectedCorners(bool Found, IReadOnlyList<double> Corners);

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

/// <summary>How the new bag and a candidate were compared (architecture §2.4).</summary>
public enum MatchMode
{
    Visual,

    /// <summary>"Matched by name only — no photo" (FR-32).</summary>
    NameOnly,
}

public enum CheckDecision
{
    Duplicate,
    New,
}

/// <summary>An existing item that may be the same bag.</summary>
/// <param name="Rank">1 is the best match.</param>
/// <param name="ThumbnailUrl">Null when the item has no processed photo.</param>
public sealed record MatchedItem(
    Guid ItemId, string Name, int Rank, ConfidenceTier Tier, MatchMode MatchMode, double Score, Uri? ThumbnailUrl);

/// <param name="Candidates">Best first, at most ten; empty when nothing similar was found.</param>
public sealed record CheckResult(Guid CheckId, IReadOnlyList<MatchedItem> Candidates);

/// <summary>What the user can enter about an item; <c>PUT</c> replaces all of it.</summary>
public sealed record ItemInput(
    string Name,
    string? Description,
    string? CountryCode,
    string? City,
    int? YearAcquired,
    string? Tags,
    string? From);

/// <summary>A choice of the "From" field.</summary>
/// <param name="ItemCount">Items that came from this person; the person can be removed when 0.</param>
public sealed record PersonSummary(Guid Id, string Name, int ItemCount);
