namespace SugarBags.Application.Indexing;

/// <summary>A request to index a photo, held by the receiver until completed.</summary>
/// <param name="Receipt">Proves that the receiver still holds the message.</param>
/// <param name="Attempt">1 for the first delivery.</param>
public sealed record IndexPhotoMessage(Guid PhotoId, string MessageId, string Receipt, long Attempt);

/// <summary>Photos waiting to be indexed.</summary>
public interface IIndexQueue
{
    Task EnqueueAsync(Guid photoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The next message, hidden from other receivers for <paramref name="hideFor"/>; null when
    /// there is none. Unless completed in that time, it is delivered again.
    /// </summary>
    Task<IndexPhotoMessage?> ReceiveAsync(TimeSpan hideFor, CancellationToken cancellationToken = default);

    /// <summary>Removes a handled message.</summary>
    Task CompleteAsync(IndexPhotoMessage message, CancellationToken cancellationToken = default);

    /// <summary>Delivers the message again after a delay.</summary>
    Task PostponeAsync(IndexPhotoMessage message, TimeSpan delay, CancellationToken cancellationToken = default);

    /// <summary>Sets aside a message that keeps failing.</summary>
    Task MoveToPoisonAsync(IndexPhotoMessage message, CancellationToken cancellationToken = default);
}
