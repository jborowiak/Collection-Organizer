namespace SugarBags.Application.Indexing;

public static class Reindexing
{
    /// <summary>
    /// Queues every photo again, for example after the model changed. Old results stay in use until
    /// the new ones replace them.
    /// </summary>
    /// <returns>The number of photos queued.</returns>
    public static async Task<int> QueueAllAsync(
        IPhotoIndexStore store, IIndexQueue queue, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(queue);
        var photos = await store.PrepareReindexAsync(cancellationToken);
        foreach (var photo in photos)
        {
            await queue.EnqueueAsync(photo, cancellationToken);
        }

        return photos.Count;
    }
}
