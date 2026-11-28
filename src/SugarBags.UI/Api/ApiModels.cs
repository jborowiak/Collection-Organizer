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
/// <param name="Page">1 is the first page.</param>
public sealed record ItemQuery(string? Name, bool WithoutPhotoOnly, ItemSort Sort, int Page, int PageSize = ItemQuery.DefaultPageSize)
{
    public const int DefaultPageSize = 60;
}

/// <param name="ThumbnailUrl">Null when there is no photo, or none has been processed yet.</param>
public sealed record ItemSummary(Guid Id, string Name, DateTimeOffset CreatedAt, int PhotoCount, Uri? ThumbnailUrl);

/// <param name="Total">Matching items on all pages.</param>
public sealed record ItemPage(IReadOnlyList<ItemSummary> Items, int Total, int Page, int PageSize);

/// <param name="NormalizedUrl">Null until the photo is processed, like the thumbnail.</param>
public sealed record PhotoDetails(
    Guid Id, PhotoSide? Side, IndexStatus Status, DateTimeOffset CreatedAt,
    Uri OriginalUrl, Uri? NormalizedUrl, Uri? ThumbnailUrl);

/// <param name="Photos">Front side first, then back, then the others, oldest first.</param>
public sealed record ItemDetails(
    Guid Id,
    string Name,
    string? Description,
    string? Brand,
    string? Country,
    string? City,
    int? YearAcquired,
    string? Source,
    string? Tags,
    string? Notes,
    DateTimeOffset CreatedAt,
    IReadOnlyList<PhotoDetails> Photos);

/// <summary>What the user can enter about an item; <c>PUT</c> replaces all of it.</summary>
public sealed record ItemInput(
    string Name,
    string? Description,
    string? Brand,
    string? Country,
    string? City,
    int? YearAcquired,
    string? Source,
    string? Tags,
    string? Notes);
