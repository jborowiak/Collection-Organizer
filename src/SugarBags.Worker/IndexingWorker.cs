using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SugarBags.Application.Indexing;

namespace SugarBags.Worker;

/// <summary>
/// Indexes queued photos one after the other. A failure is retried with growing delays; after the
/// last attempt the photo is marked "Failed" and the message moves to the poison queue. Waiting for
/// a retry does not hold up other photos.
/// </summary>
public sealed partial class IndexingWorker(
    IIndexQueue queue, IServiceScopeFactory scopes, IndexingOptions options, ILogger<IndexingWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var idle = options.MinPollDelay;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await queue.ReceiveAsync(options.ProcessingTimeout, stoppingToken) is { } message)
                {
                    await HandleAsync(message, stoppingToken);
                    idle = options.MinPollDelay;
                    continue;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // The queue or database is unreachable: wait and carry on. An unfinished message
                // is delivered again.
                LogLoopFailed(exception);
                idle = options.MaxPollDelay;
            }

            try
            {
                await Task.Delay(idle, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            idle = TimeSpan.FromTicks(Math.Min(idle.Ticks * 2, options.MaxPollDelay.Ticks));
        }
    }

    private async Task HandleAsync(IndexPhotoMessage message, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();

        // More attempts than allowed: earlier ones ended without a result, for example because
        // the process crashed. Do not try again.
        if (message.Attempt > options.MaxAttempts)
        {
            await GiveUpAsync(scope.ServiceProvider, message, cancellationToken);
            return;
        }

        try
        {
            var indexer = scope.ServiceProvider.GetRequiredService<PhotoIndexer>();
            if (await indexer.IndexAsync(message.PhotoId, cancellationToken))
            {
                LogIndexed(message.PhotoId);
            }
            else
            {
                LogGone(message.PhotoId);
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogAttemptFailed(exception, message.PhotoId, message.Attempt, options.MaxAttempts);
            if (message.Attempt >= options.MaxAttempts)
            {
                await GiveUpAsync(scope.ServiceProvider, message, cancellationToken);
            }
            else
            {
                await queue.PostponeAsync(message, options.DelayAfter(message.Attempt), cancellationToken);
            }

            return;
        }

        await queue.CompleteAsync(message, cancellationToken);
    }

    private async Task GiveUpAsync(IServiceProvider services, IndexPhotoMessage message, CancellationToken cancellationToken)
    {
        // In this order: if marking fails, the message stays and this is tried again.
        await services.GetRequiredService<IPhotoIndexStore>().MarkFailedAsync(message.PhotoId, cancellationToken);
        await queue.MoveToPoisonAsync(message, cancellationToken);
        LogGivenUp(message.PhotoId);
    }

    [LoggerMessage(LogLevel.Information, "Indexed photo {PhotoId}")]
    private partial void LogIndexed(Guid photoId);

    [LoggerMessage(LogLevel.Information, "Photo {PhotoId} no longer exists; nothing to index")]
    private partial void LogGone(Guid photoId);

    [LoggerMessage(LogLevel.Warning, "Indexing photo {PhotoId} failed (attempt {Attempt} of {MaxAttempts})")]
    private partial void LogAttemptFailed(Exception exception, Guid photoId, long attempt, int maxAttempts);

    [LoggerMessage(LogLevel.Error, "Gave up indexing photo {PhotoId}; moved to the poison queue")]
    private partial void LogGivenUp(Guid photoId);

    [LoggerMessage(LogLevel.Error, "The indexing loop failed and will continue")]
    private partial void LogLoopFailed(Exception exception);
}
