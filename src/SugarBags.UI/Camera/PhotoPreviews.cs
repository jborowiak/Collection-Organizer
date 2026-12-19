namespace SugarBags.UI.Camera;

/// <summary>
/// The cut-outs of a just-saved item's photos, handed from the add page to the item page. The server
/// needs a moment to make its own; until then the item page shows these instead of the original photo.
/// </summary>
public sealed class PhotoPreviews(PhotoUrls urls)
{
    private readonly Dictionary<Guid, IReadOnlyList<string>> _byItem = [];

    /// <summary>Takes over the URLs, one per photo in upload order; <see cref="ReleaseAsync"/> frees them.</summary>
    public void Set(Guid itemId, IReadOnlyList<string> cutOutUrls) => _byItem[itemId] = cutOutUrls;

    /// <summary>The cut-out URL of the photo at <paramref name="index"/> (upload order), if there is one.</summary>
    public string? Get(Guid itemId, int index) =>
        _byItem.TryGetValue(itemId, out var list) && index >= 0 && index < list.Count ? list[index] : null;

    public async Task ReleaseAsync(Guid itemId)
    {
        if (_byItem.Remove(itemId, out var list))
        {
            await urls.RevokeAsync([.. list]);
        }
    }
}
