using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SugarBags.Application.Identity;
using SugarBags.Domain;
using SugarBags.Infrastructure.Persistence;
using Testcontainers.Azurite;
using Testcontainers.PostgreSql;

namespace SugarBags.Infrastructure.Tests;

/// <summary>
/// A fresh PostgreSQL (without any extension) and storage emulator in Docker, shared by all tests
/// and initialized the way the API does it at startup.
/// </summary>
public sealed class InfrastructureFixture : IAsyncLifetime
{
    // Keep in step with docker-compose.yml.
    private const string PostgresImage = "pgvector/pgvector:0.8.7-pg18";
    private const string AzuriteImage = "mcr.microsoft.com/azure-storage/azurite:3.38.0";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImage).Build();

    private readonly AzuriteContainer _azurite = new AzuriteBuilder(AzuriteImage)
        .WithCommand("--skipApiVersionCheck")
        .Build();

    private ServiceProvider? _services;
    private AsyncServiceScope _scope;

    public IServiceProvider Services => _services!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _azurite.StartAsync());
        _services = CreateServices(useDevelopmentUser: true);
        await _services.InitializeInfrastructureAsync();
        _scope = _services.CreateAsyncScope();
    }

    public async Task DisposeAsync()
    {
        if (_services is not null)
        {
            await _scope.DisposeAsync();
            await _services.DisposeAsync();
        }

        await _postgres.DisposeAsync();
        await _azurite.DisposeAsync();
    }

    public ServiceProvider CreateServices(bool useDevelopmentUser)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Database"] = _postgres.GetConnectionString(),
                ["ConnectionStrings:Storage"] = _azurite.GetConnectionString(),
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration, useDevelopmentUser);
        return services.BuildServiceProvider(validateScopes: true);
    }

    /// <summary>A new context that acts for the given user.</summary>
    public SugarBagsDbContext CreateContext(Guid userId) => new(
        _scope.ServiceProvider.GetRequiredService<DbContextOptions<SugarBagsDbContext>>(),
        new FixedUser(userId));

    /// <summary>A new user with a collection, an item with a photo and embedding, and a check.</summary>
    public async Task<Sample> CreateSampleAsync(string name = "Café Crème")
    {
        var user = new User { ExternalId = Guid.NewGuid().ToString() };
        var collection = new Collection { Name = "Sugar bags" };
        user.Collections.Add(collection);
        var item = new Item { Name = name };
        collection.Items.Add(item);
        var photo = new ItemPhoto { OriginalBlob = "original.jpg" };
        item.Photos.Add(photo);
        photo.Embeddings.Add(new PhotoEmbedding { ModelVersion = EmbeddingModel.Version, Embedding = Vector(1) });
        var check = new DuplicateCheck { CollectionId = collection.Id, QueryName = name };
        check.Candidates.Add(new CheckCandidate { ItemId = item.Id, Rank = 1, FinalScore = 0.9, MatchMode = MatchMode.NameOnly });

        await using var context = CreateContext(user.Id);
        context.Add(user);
        context.Add(check);
        await context.SaveChangesAsync();
        return new Sample(user.Id, collection.Id, item.Id, photo.Id, check.Id);
    }

    /// <summary>A reproducible vector of length 1.</summary>
    public static float[] Vector(int seed)
    {
        var random = new Random(seed);
        var values = Enumerable.Range(0, EmbeddingModel.Dimensions).Select(_ => (float)(random.NextDouble() - 0.5)).ToArray();
        var norm = MathF.Sqrt(values.Sum(v => v * v));
        return values.Select(v => v / norm).ToArray();
    }

    private sealed record FixedUser(Guid UserId) : ICurrentUser;
}

public sealed record Sample(Guid UserId, Guid CollectionId, Guid ItemId, Guid PhotoId, Guid CheckId);

[CollectionDefinition(Name)]
public sealed class InfrastructureCollection : ICollectionFixture<InfrastructureFixture>
{
    public const string Name = "Infrastructure";
}
