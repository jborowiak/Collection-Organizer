using Microsoft.EntityFrameworkCore;
using SugarBags.Application.Identity;
using SugarBags.Domain;
using SugarBags.Infrastructure.Persistence;

namespace SugarBags.Infrastructure.Identity;

public sealed class UserAccounts(SugarBagsDbContext context) : IUserAccounts
{
    /// <summary>The MVP has one collection per user.</summary>
    public const string DefaultCollectionName = "Sugar bags";

    private const int DisplayNameMaxLength = 200;

    public async Task<Guid> GetOrCreateAsync(
        string externalId, string? displayName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalId);
        if (await FindAsync(externalId, cancellationToken) is { } existing)
        {
            return existing;
        }

        var name = displayName?.Trim();
        var user = new User
        {
            ExternalId = externalId,
            DisplayName = string.IsNullOrEmpty(name) ? null : name[..Math.Min(name.Length, DisplayNameMaxLength)],
        };
        user.Collections.Add(new Collection { Name = DefaultCollectionName });
        context.Users.Add(user);
        try
        {
            // One transaction: never a user without a collection.
            await context.SaveChangesAsync(cancellationToken);
            return user.Id;
        }
        catch (DbUpdateException)
        {
            // The app's first requests arrive together; another one may have created the user.
            context.ChangeTracker.Clear();
            if (await FindAsync(externalId, cancellationToken) is { } created)
            {
                return created;
            }

            throw;
        }
    }

    private Task<Guid?> FindAsync(string externalId, CancellationToken cancellationToken) => context.Users
        .Where(u => u.ExternalId == externalId)
        .Select(u => (Guid?)u.Id)
        .SingleOrDefaultAsync(cancellationToken);
}
