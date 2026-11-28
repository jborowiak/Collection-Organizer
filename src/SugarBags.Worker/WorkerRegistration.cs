using Microsoft.Extensions.DependencyInjection;
using SugarBags.Application.Indexing;

namespace SugarBags.Worker;

public static class WorkerRegistration
{
    /// <summary>
    /// The indexer and, when enabled, the background service that runs it. The caller registers
    /// the vision services, storage, queue and index store.
    /// </summary>
    public static IServiceCollection AddPhotoIndexing(this IServiceCollection services, IndexingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        services.AddSingleton(options);
        services.AddScoped<PhotoIndexer>();
        if (options.Enabled)
        {
            services.AddHostedService<IndexingWorker>();
        }

        return services;
    }
}
