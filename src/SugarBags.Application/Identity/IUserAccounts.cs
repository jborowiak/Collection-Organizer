namespace SugarBags.Application.Identity;

/// <summary>The app's users, created on their first sign-in.</summary>
public interface IUserAccounts
{
    /// <summary>
    /// The id of the user with this identity, creating the user and an empty collection the first
    /// time. Safe to call from several requests at once.
    /// </summary>
    /// <param name="externalId">The identity provider's stable id (the token's <c>oid</c>).</param>
    /// <param name="displayName">Stored when the user is created.</param>
    Task<Guid> GetOrCreateAsync(string externalId, string? displayName, CancellationToken cancellationToken = default);
}
