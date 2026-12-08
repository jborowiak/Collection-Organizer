namespace SugarBags.Application.Catalog;

/// <summary>
/// Managing and browsing the current user's collection. Items and photos of other users do not
/// exist as far as this service is concerned.
/// </summary>
public interface ICatalogService
{
    Task<ItemPage> ListAsync(ItemQuery query, CancellationToken cancellationToken = default);

    Task<ItemDetails?> GetAsync(Guid itemId, CancellationToken cancellationToken = default);

    /// <param name="input">Must have passed <see cref="CatalogValidation.Check(ItemInput)"/>.</param>
    /// <param name="checkId">
    /// A duplicate check that showed the item to be new: its photo, if any, becomes the item's
    /// first photo. Not together with <paramref name="photo"/>.
    /// </param>
    Task<CreateItemResult> CreateAsync(
        ItemInput input, NewPhoto? photo, Guid? checkId, CancellationToken cancellationToken = default);

    /// <summary>Replaces everything the user can enter.</summary>
    /// <returns>False when there is no such item.</returns>
    Task<bool> UpdateAsync(Guid itemId, ItemInput input, CancellationToken cancellationToken = default);

    /// <summary>Removes the item, its photos and their files for good.</summary>
    /// <returns>False when there is no such item.</returns>
    Task<bool> DeleteAsync(Guid itemId, CancellationToken cancellationToken = default);

    /// <summary>Stores the photo and queues it for indexing.</summary>
    /// <returns>The id of the new photo, or null when there is no such item.</returns>
    Task<Guid?> AddPhotoAsync(Guid itemId, NewPhoto photo, CancellationToken cancellationToken = default);

    /// <summary>Removes a photo and its files for good.</summary>
    /// <returns>False when there is no such photo.</returns>
    Task<bool> DeletePhotoAsync(Guid photoId, CancellationToken cancellationToken = default);

    /// <summary>The countries of the user's items with the number of items, and the items without one.</summary>
    /// <returns>In the order of the country list; the group without a country is last.</returns>
    Task<IReadOnlyList<CountryCount>> ListCountriesAsync(CancellationToken cancellationToken = default);

    Task<CollectionStats> GetStatsAsync(CancellationToken cancellationToken = default);
}
