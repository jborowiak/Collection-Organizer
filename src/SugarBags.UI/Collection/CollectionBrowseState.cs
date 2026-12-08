using SugarBags.UI.Api;

namespace SugarBags.UI.Collection;

/// <summary>
/// What the collection page showed last: filter, sort and the items loaded so far. Lets "back"
/// from an item return to the same place instead of starting from the top. Lives as long as the
/// app's tab.
/// </summary>
public sealed class CollectionBrowseState
{
    /// <summary>
    /// Kept items are reused only this long: their photo links are valid for 15 minutes
    /// (architecture §7, SAS URLs).
    /// </summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(10);

    public string Name { get; set; } = "";

    public bool WithoutPhotoOnly { get; set; }

    /// <summary>A country code, <see cref="ItemQuery.NoCountry"/>, or null for all countries.</summary>
    public string? Country { get; set; }

    /// <summary>The countries to choose from, with the number of items; loaded with the stats.</summary>
    public IReadOnlyList<CountryCount>? Countries { get; set; }

    public ItemSort Sort { get; set; } = ItemSort.Newest;

    public List<ItemSummary> Items { get; } = [];

    /// <summary>
    /// The last collection stats, shown at once on return, so that the page above the list has
    /// its final height when the scroll position is restored.
    /// </summary>
    public CollectionStats? Stats { get; set; }

    /// <summary>Matching items on all pages; null before the first page has loaded.</summary>
    public int? Total { get; set; }

    /// <summary>The last page loaded; 0 before the first.</summary>
    public int LoadedPages { get; set; }

    public DateTimeOffset LoadedAt { get; set; }

    public bool HasMore => Total is null || Items.Count < Total;

    public bool IsFresh => LoadedPages > 0 && DateTimeOffset.UtcNow - LoadedAt < MaxAge;

    /// <summary>Forgets the loaded items, keeping filter and sort.</summary>
    public void Clear()
    {
        Items.Clear();
        Total = null;
        LoadedPages = 0;
    }
}
