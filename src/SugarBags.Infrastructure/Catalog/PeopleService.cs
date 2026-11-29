using Microsoft.EntityFrameworkCore;
using Npgsql;
using SugarBags.Application.Catalog;
using SugarBags.Infrastructure.Persistence;

namespace SugarBags.Infrastructure.Catalog;

/// <summary>
/// The current user's people of the "From" field. The query filters hide everyone else's people.
/// </summary>
public sealed class PeopleService(SugarBagsDbContext context) : IPeopleService
{
    public async Task<IReadOnlyList<PersonSummary>> ListAsync(CancellationToken cancellationToken = default)
    {
        return await context.People
            .OrderBy(p => SugarBagsDbContext.ImmutableUnaccent(p.Name).ToLower())
            .ThenBy(p => p.Id)
            .Select(p => new PersonSummary(p.Id, p.Name, context.Items.Count(i => i.FromPersonId == p.Id)))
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

        if (await context.Items.AnyAsync(i => i.FromPersonId == personId, cancellationToken))
        {
            return PersonOutcome.InUse;
        }

        // The database refuses the removal if an item got this person in the meantime.
        try
        {
            await context.People.Where(p => p.Id == personId).ExecuteDeleteAsync(cancellationToken);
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
