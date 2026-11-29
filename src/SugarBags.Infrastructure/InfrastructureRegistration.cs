using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Queues;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SugarBags.Application.Catalog;
using SugarBags.Application.DuplicateDetection;
using SugarBags.Application.Identity;
using SugarBags.Application.Indexing;
using SugarBags.Application.Storage;
using SugarBags.Domain;
using SugarBags.Infrastructure.Catalog;
using SugarBags.Infrastructure.DuplicateDetection;
using SugarBags.Infrastructure.Identity;
using SugarBags.Infrastructure.Indexing;
using SugarBags.Infrastructure.Persistence;
using SugarBags.Infrastructure.Storage;

namespace SugarBags.Infrastructure;

public static class InfrastructureRegistration
{
    /// <summary>Database, photo storage, index queue and store, catalog and current user.</summary>
    /// <param name="useDevelopmentUser">
    /// Run everything as one fixed local user. Otherwise the host signs in each request's user
    /// (<see cref="SignedInUser"/>).
    /// </param>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration, bool useDevelopmentUser)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var database = configuration.GetConnectionString("Database");
        if (string.IsNullOrWhiteSpace(database))
        {
            throw new InvalidOperationException("ConnectionStrings:Database is not configured.");
        }

        // Retries cover the first request after the database has been idle (architecture §8.1).
        services.AddDbContext<SugarBagsDbContext>(options => options.UseNpgsql(
            database,
            npgsql => npgsql.UseVector().EnableRetryOnFailure()));

        if (useDevelopmentUser)
        {
            services.AddScoped<ICurrentUser, DevelopmentCurrentUser>();
        }
        else
        {
            services.AddScoped<SignedInUser>();
            services.AddScoped<ICurrentUser>(p => p.GetRequiredService<SignedInUser>());
        }

        var storage = StorageOptions.Read(configuration);
        storage.Validate();
        services.AddSingleton(storage);
        services.AddSingleton(TimeProvider.System);

        // Queue messages are Base64, which every Azure Storage tool understands.
        var queueOptions = new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 };
        services.AddSingleton(_ => storage.UsesConnectionString
            ? new BlobServiceClient(storage.ConnectionString)
            : new BlobServiceClient(storage.BlobServiceUri, new DefaultAzureCredential()));
        services.AddSingleton(_ => storage.UsesConnectionString
            ? new QueueServiceClient(storage.ConnectionString, queueOptions)
            : new QueueServiceClient(storage.QueueServiceUri, new DefaultAzureCredential(), queueOptions));

        services.AddSingleton<BlobPhotoStorage>();
        services.AddSingleton<IPhotoStorage>(p => p.GetRequiredService<BlobPhotoStorage>());
        services.AddSingleton<StorageIndexQueue>();
        services.AddSingleton<IIndexQueue>(p => p.GetRequiredService<StorageIndexQueue>());

        services.AddScoped<IUserAccounts, UserAccounts>();
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<IPeopleService, PeopleService>();
        services.AddScoped<IPhotoIndexStore, PhotoIndexStore>();

        // The pipeline itself, its options and the image processing are registered by the host.
        services.AddSingleton<KeypointCache>();
        services.AddScoped<ICandidateRetriever, SqlCandidateRetriever>();
        services.AddScoped<IDuplicateCheckService, DuplicateCheckService>();

        return services;
    }

    /// <summary>
    /// Called at startup: applies pending migrations (the app runs as one replica), creates missing
    /// containers and queues, and in development the local user with a collection.
    /// </summary>
    public static async Task InitializeInfrastructureAsync(
        this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var context = provider.GetRequiredService<SugarBagsDbContext>();

        await context.Database.MigrateAsync(cancellationToken);
        await provider.GetRequiredService<BlobPhotoStorage>().EnsureCreatedAsync(cancellationToken);
        await provider.GetRequiredService<StorageIndexQueue>().EnsureCreatedAsync(cancellationToken);

        if (provider.GetRequiredService<ICurrentUser>() is DevelopmentCurrentUser)
        {
            await SeedDevelopmentUserAsync(context, cancellationToken);
        }
    }

    private static async Task SeedDevelopmentUserAsync(SugarBagsDbContext context, CancellationToken cancellationToken)
    {
        if (await context.Users.AnyAsync(u => u.Id == DevelopmentCurrentUser.Id, cancellationToken))
        {
            return;
        }

        var user = new User
        {
            Id = DevelopmentCurrentUser.Id,
            ExternalId = DevelopmentCurrentUser.ExternalId,
            DisplayName = "Development user",
        };
        user.Collections.Add(new Collection { Id = DevelopmentCurrentUser.CollectionId, Name = "Sugar bags" });
        context.Users.Add(user);
        await context.SaveChangesAsync(cancellationToken);
    }
}
