using Microsoft.EntityFrameworkCore;
using Npgsql;
using SugarBags.Application.Catalog;
using SugarBags.Infrastructure.Persistence;

namespace SugarBags.Infrastructure.Catalog;

/// <summary>
/// The people of the "From" field. The table holds only ids and names, so it is not divided by
/// user: whether a person is in use counts every user's items.
/// </summary>
public sealed class PeopleService(SugarBagsDbContext context) : IPeopleService
{
    public async Task<IReadOnlyList<PersonSummary>> ListAsync(CancellationToken cancellationToken = default)
    {
        // Every user's items, without the deleted ones.
        var items = context.Items.IgnoreQueryFilters([SugarBagsDbContext.OwnershipFilter]);
        return await context.People
            .OrderBy(p => SugarBagsDbContext.ImmutableUnaccent(p.Name).ToLower())
            .ThenBy(p => p.Id)
            .Select(p => new PersonSummary(p.Id, p.Name, items.Count(i => i.FromPersonId == p.Id)))
            .ToListAsync(cancellationToken);
    }

    public async Task<PersonOutcome> RenameAsync(
        Guid personId, string name, CancellationToken cancellationToken = default)
    {
        var person = await context.People.SingleOrDefaultAsync(p => p.Id == personId, cancellationToken);
        if (person is null)
        {
            return PersonOutcome.NotFound;
        }

        var trimmed = name.Trim();
        // The person's own name does not count: changing only upper and lower case is allowed.
        var taken = await context.People.AnyAsync(
            p => p.Id != personId && p.Name.ToLower() == trimmed.ToLower(), cancellationToken);
        if (taken)
        {
            return PersonOutcome.NameTaken;
        }

        person.Name = trimmed;
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsViolation(exception, PostgresErrorCodes.UniqueViolation))
        {
            return PersonOutcome.NameTaken;
        }

        return PersonOutcome.Done;
    }

    public async Task<PersonOutcome> DeleteAsync(Guid personId, CancellationToken cancellationToken = default)
    {
        var person = await context.People.SingleOrDefaultAsync(p => p.Id == personId, cancellationToken);
        if (person is null)
        {
            return PersonOutcome.NotFound;
        }

        var allItems = context.Items.IgnoreQueryFilters([SugarBagsDbContext.OwnershipFilter]);
        if (await allItems.AnyAsync(i => i.FromPersonId == personId, cancellationToken))
        {
            return PersonOutcome.InUse;
        }

        // Deleted items lose the connection; nobody sees them. The database refuses the removal if
        // an item got this person in the meantime.
        var strategy = context.Database.CreateExecutionStrategy();
        try
        {
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
                await context.Items.IgnoreQueryFilters()
                    .Where(i => i.FromPersonId == personId && i.DeletedAt != null)
                    .ExecuteUpdateAsync(i => i.SetProperty(x => x.FromPersonId, (Guid?)null), cancellationToken);
                await context.People.Where(p => p.Id == personId).ExecuteDeleteAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            });
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return PersonOutcome.InUse;
        }

        return PersonOutcome.Done;
    }

    internal static bool IsViolation(DbUpdateException exception, string sqlState) =>
        exception.InnerException is PostgresException postgres && postgres.SqlState == sqlState;
}
