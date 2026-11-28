using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pgvector;
using SugarBags.Domain;
using SugarBags.Infrastructure.Identity;
using SugarBags.Infrastructure.Persistence;

namespace SugarBags.Infrastructure.Tests;

[Collection(InfrastructureCollection.Name)]
public class PersistenceTests(InfrastructureFixture fixture)
{
    private async Task<List<string>> StringsAsync(string sql)
    {
        await using var context = fixture.CreateContext(Guid.Empty);
        return await context.Database.SqlQueryRaw<string>(sql).ToListAsync();
    }

    [Fact]
    public async Task MigrationsCreateExtensionsFunctionAndNameIndexes()
    {
        var extensions = await StringsAsync("SELECT extname::text AS \"Value\" FROM pg_extension");
        Assert.Subset(extensions.ToHashSet(), new HashSet<string> { "vector", "pg_trgm", "unaccent" });

        Assert.Equal(
            ["Cafe Creme"],
            await StringsAsync("SELECT immutable_unaccent('Café Crème') AS \"Value\""));

        var indexes = await StringsAsync("SELECT indexdef AS \"Value\" FROM pg_indexes WHERE schemaname = 'public'");
        Assert.Equal(2, indexes.Count(i => i.Contains("gin_trgm_ops") && i.Contains("lower(immutable_unaccent(")));
        Assert.DoesNotContain(indexes, i => i.Contains("hnsw") || i.Contains("ivfflat"));
    }

    [Fact]
    public async Task ModelAndMigrationsAgree()
    {
        await using var context = fixture.CreateContext(Guid.Empty);

        Assert.False(context.Database.HasPendingModelChanges());
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task NameSearchIgnoresCaseAndAccentsAndCanUseTheIndex()
    {
        var sample = await fixture.CreateSampleAsync("Kawiarnia ŻÓŁĆ Café");
        await using var context = fixture.CreateContext(sample.UserId);
        var query = context.Items.Where(i =>
            EF.Functions.Like(SugarBagsDbContext.ImmutableUnaccent(i.Name).ToLower(), "%zolc cafe%"));

        Assert.Equal(sample.ItemId, (await query.SingleAsync()).Id);

        await context.Database.OpenConnectionAsync();
        await context.Database.ExecuteSqlRawAsync("SET enable_seqscan = off");
        var plan = await context.Database.SqlQueryRaw<string>(
                """
                EXPLAIN SELECT * FROM "Items" WHERE lower(immutable_unaccent("Name")) LIKE '%zolc%'
                """)
            .ToListAsync();
        await context.Database.ExecuteSqlRawAsync("RESET enable_seqscan");

        Assert.Contains(plan, line => line.Contains("IX_Items_Name_Trigram"));
    }

    [Fact]
    public async Task EmbeddingsRoundTripAndAreSearchableByCosineDistance()
    {
        var sample = await fixture.CreateSampleAsync();
        await using (var context = fixture.CreateContext(sample.UserId))
        {
            var stored = await context.PhotoEmbeddings.SingleAsync(e => e.PhotoId == sample.PhotoId);
            Assert.Equal(InfrastructureFixture.Vector(1), stored.Embedding);

            context.Add(new PhotoEmbedding
            {
                PhotoId = sample.PhotoId,
                RotationDeg = 180,
                ModelVersion = EmbeddingModel.Version,
                Embedding = InfrastructureFixture.Vector(2),
            });
            // A change inside the array must be noticed.
            stored.Embedding[0] += 0.25f;
            await context.SaveChangesAsync();
        }

        await using var reader = fixture.CreateContext(sample.UserId);
        var changed = await reader.PhotoEmbeddings.SingleAsync(e => e.PhotoId == sample.PhotoId && e.RotationDeg == 0);
        Assert.Equal(InfrastructureFixture.Vector(1)[0] + 0.25f, changed.Embedding[0]);

        var query = new Vector(InfrastructureFixture.Vector(2));
        var nearest = await reader.Database
            .SqlQuery<int>($"""
                SELECT "RotationDeg" AS "Value" FROM "PhotoEmbeddings"
                WHERE "PhotoId" = {sample.PhotoId} ORDER BY "Embedding" <=> {query}
                """)
            .ToListAsync();
        Assert.Equal([180, 0], nearest);
    }

    [Fact]
    public async Task RejectsAnEmbeddingOfTheWrongLength()
    {
        var sample = await fixture.CreateSampleAsync();
        await using var context = fixture.CreateContext(sample.UserId);
        context.Add(new PhotoEmbedding
        {
            PhotoId = sample.PhotoId,
            RotationDeg = 90,
            ModelVersion = EmbeddingModel.Version,
            Embedding = [1, 0, 0],
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task ItemsNeedNoPhotoAndPhotosNoSide()
    {
        var sample = await fixture.CreateSampleAsync();
        var bare = new Item { CollectionId = sample.CollectionId, Name = "No photo" };
        await using (var context = fixture.CreateContext(sample.UserId))
        {
            context.Add(bare);
            await context.SaveChangesAsync();
        }

        await using var reader = fixture.CreateContext(sample.UserId);
        var stored = await reader.Items.Include(i => i.Photos).SingleAsync(i => i.Id == bare.Id);
        Assert.Empty(stored.Photos);
        Assert.Equal(1, stored.CopiesOwned);
        var photo = await reader.ItemPhotos.SingleAsync(p => p.Id == sample.PhotoId);
        Assert.Null(photo.Side);
        Assert.Null(photo.Corners);
        Assert.Equal(IndexStatus.Pending, photo.IndexStatus);
    }

    [Fact]
    public async Task UsersSeeOnlyTheirOwnData()
    {
        var mine = await fixture.CreateSampleAsync("Mine");
        var theirs = await fixture.CreateSampleAsync("Theirs");

        await using var context = fixture.CreateContext(mine.UserId);

        Assert.Equal(mine.CollectionId, (await context.Collections.SingleAsync()).Id);
        Assert.Equal(mine.ItemId, (await context.Items.SingleAsync()).Id);
        Assert.Equal(mine.PhotoId, (await context.ItemPhotos.SingleAsync()).Id);
        Assert.Equal(mine.PhotoId, (await context.PhotoEmbeddings.SingleAsync()).PhotoId);
        Assert.Equal(mine.CheckId, (await context.DuplicateChecks.SingleAsync()).Id);
        Assert.Equal(mine.CheckId, (await context.CheckCandidates.SingleAsync()).CheckId);
        Assert.Null(await context.Items.FirstOrDefaultAsync(i => i.Id == theirs.ItemId));
        Assert.Null(await context.Items.FindAsync(theirs.ItemId));
    }

    [Fact]
    public async Task SoftDeletedItemsDisappearWithEverythingOfTheirs()
    {
        var sample = await fixture.CreateSampleAsync();
        await using (var context = fixture.CreateContext(sample.UserId))
        {
            (await context.Items.SingleAsync()).DeletedAt = DateTimeOffset.UtcNow;
            await context.SaveChangesAsync();
        }

        await using var reader = fixture.CreateContext(sample.UserId);
        Assert.Empty(await reader.Items.ToListAsync());
        Assert.Empty(await reader.ItemPhotos.ToListAsync());
        Assert.Empty(await reader.PhotoEmbeddings.ToListAsync());
        Assert.Empty(await reader.CheckCandidates.ToListAsync());
        Assert.Single(await reader.DuplicateChecks.ToListAsync());

        // Still there, and still only for its owner, when only soft delete is switched off.
        var deleted = await reader.Items.IgnoreQueryFilters([SugarBagsDbContext.SoftDeleteFilter]).SingleAsync();
        Assert.Equal(sample.ItemId, deleted.Id);
    }

    [Fact]
    public async Task StartupCreatesTheDevelopmentUserOnce()
    {
        await using var services = fixture.CreateServices(useDevelopmentUser: true);
        await services.InitializeInfrastructureAsync();
        await services.InitializeInfrastructureAsync();

        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<SugarBagsDbContext>();
        Assert.Equal(DevelopmentCurrentUser.CollectionId, (await context.Collections.SingleAsync()).Id);
        Assert.Equal(1, await context.Users.CountAsync(u => u.ExternalId == DevelopmentCurrentUser.ExternalId));
    }

    [Fact]
    public async Task WithoutSignInNoDataCanBeRead()
    {
        await using var services = fixture.CreateServices(useDevelopmentUser: false);
        await services.InitializeInfrastructureAsync();

        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<SugarBagsDbContext>();
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => context.Items.ToListAsync());
    }
}
