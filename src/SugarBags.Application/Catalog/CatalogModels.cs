using SugarBags.Domain;

namespace SugarBags.Application.Catalog;

/// <summary>What the user can enter about an item.</summary>
/// <param name="CountryCode">A code from <c>CountryList</c>; null for no country.</param>
/// <param name="From">The name of the person it came from; a new name adds a person.</param>
public sealed record ItemInput(
    string? Name,
    string? Description = null,
    string? CountryCode = null,
    string? City = null,
    int? YearAcquired = null,
    string? Tags = null,
    string? From = null);

/// <summary>A photo file that passed <see cref="PhotoFile.Check"/>.</summary>
/// <param name="Corners">Eight shares (0..1): x and y of four points; null to detect them.</param>
public sealed record NewPhoto(byte[] Content, PhotoFormat Format, PhotoSide? Side = null, double[]? Corners = null);

/// <param name="ItemId">The new item, or null when it was not created.</param>
/// <param name="CheckError">Why the duplicate check could not be used.</param>
public sealed record CreateItemResult(Guid? ItemId, UserMessage? CheckError = null);

public enum ItemSort
{
    /// <summary>Most recently added first.</summary>
    Newest,

    Oldest,

    /// <summary>Alphabetically, ignoring case and accents.</summary>
    Name,
}

/// <param name="Name">Part of a name; case and accents do not matter.</param>
/// <param name="HasPhoto">Only items with (true) or without (false) a photo.</param>
/// <param name="Country">
/// Only items of this country: a code, or <see cref="NoCountry"/> for items without one; null for all.
/// </param>
/// <param name="Page">1 is the first page.</param>
public sealed record ItemQuery(
    string? Name = null,
    bool? HasPhoto = null,
    ItemSort Sort = ItemSort.Newest,
    int Page = 1,
    int PageSize = ItemQuery.DefaultPageSize,
    string? Country = null)
{
    public const string NoCountry = "none";
    public const int DefaultPageSize = 30;
    public const int MaxPageSize = 100;
}

/// <param name="ThumbnailUrl">Null when there is no photo, or none has been indexed yet.</param>
public sealed record ItemSummary(Guid Id, string Name, DateTimeOffset CreatedAt, int PhotoCount, Uri? ThumbnailUrl);

/// <param name="Total">Matching items on all pages.</param>
public sealed record ItemPage(IReadOnlyList<ItemSummary> Items, int Total, int Page, int PageSize);

/// <param name="NormalizedUrl">Null until the photo is indexed, like the thumbnail.</param>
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

/// <param name="Code">Null for the items without a country.</param>
public sealed record CountryCount(string? Code, int Count);

/// <param name="ShareWithPhotos">0..1; 0 for an empty collection.</param>
/// <param name="DatabaseBytes">Size of the whole database, to watch the free tier's limit.</param>
public sealed record CollectionStats(int ItemCount, int ItemsWithPhotos, double ShareWithPhotos, long DatabaseBytes);
