using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SugarBags.Domain;
using SugarBags.Infrastructure.Persistence;

namespace SugarBags.Infrastructure.Catalog;

/// <summary>Made-up items without photos, for performance checks in development.</summary>
public static class SyntheticItems
{
    public const string Tag = "synthetic";

    private const int BatchSize = 1000;

    private static readonly string[] Places =
        ["Café", "Kawiarnia", "Pasticceria", "Bäckerei", "Hotel", "Bar", "Restaurant", "Crêperie", "Cukiernia", "Brasserie"];

    private static readonly string[] Names =
    [
        "Złoty Róg", "Müller", "São Bento", "Crème de la Crème", "Łąka", "Peña", "Zur Post", "Ågren", "Dvořák", "Central",
        "Bella Vista", "Pod Lipą", "Æbleskiven", "Köln", "Montaña", "Świt", "Aurora", "Nero", "Belvedere", "Garçon",
    ];

    private static readonly string[] Countries = ["Poland", "Italy", "Spain", "France", "Germany", "Portugal", "Czechia"];

    /// <summary>Adds items to the first collection of the current user.</summary>
    public static async Task<int> AddAsync(IServiceProvider services, int count, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<SugarBagsDbContext>();
        var collectionId = (await context.Collections.OrderBy(c => c.Id).FirstAsync(cancellationToken)).Id;

        var random = new Random(count);
        var now = DateTimeOffset.UtcNow;
        string Pick(string[] values) => values[random.Next(values.Length)];

        for (var added = 0; added < count;)
        {
            for (var i = 0; i < BatchSize && added < count; i++, added++)
            {
                var name = Pick(Names);
                context.Items.Add(new Item
                {
                    CollectionId = collectionId,
                    Name = $"{Pick(Places)} {name} #{added + 1}",
                    Brand = name,
                    Country = Pick(Countries),
                    Tags = Tag,
                    CreatedAt = now - TimeSpan.FromMinutes(count - added),
                });
            }

            await context.SaveChangesAsync(cancellationToken);
            context.ChangeTracker.Clear();
        }

        // Fresh statistics, so that the database plans queries as it would after a while.
        await context.Database.ExecuteSqlRawAsync("ANALYZE \"Items\"", cancellationToken);
        return count;
    }
}
