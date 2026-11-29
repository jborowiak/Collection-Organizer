namespace SugarBags.Application.Catalog;

/// <param name="ItemCount">Items that came from this person; the person can be removed when 0.</param>
public sealed record PersonSummary(Guid Id, string Name, int ItemCount);

public enum PersonOutcome
{
    Done,
    NotFound,

    /// <summary>Another person already has this name.</summary>
    NameTaken,

    /// <summary>Items are connected to this person.</summary>
    InUse,
}

/// <summary>
/// The current user's people of the "From" field (FR-09); other users' people do not exist as far
/// as this service is concerned. New ones come into being when an item is saved with a name that
/// is not in the list yet.
/// </summary>
public interface IPeopleService
{
    /// <summary>Everyone, by name.</summary>
    Task<IReadOnlyList<PersonSummary>> ListAsync(CancellationToken cancellationToken = default);

    /// <param name="name">Must have passed <see cref="CatalogValidation.CheckPersonName"/>.</param>
    Task<PersonOutcome> RenameAsync(Guid personId, string name, CancellationToken cancellationToken = default);

    /// <summary>Removes a person that no item is connected to (deleted items do not count).</summary>
    Task<PersonOutcome> DeleteAsync(Guid personId, CancellationToken cancellationToken = default);
}
