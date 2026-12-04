using System.Text.Json;
using Azure.Storage.Queues;
using Azure.Storage.Queues.Models;
using OpenTelemetry;
using SugarBags.Application.Indexing;

namespace SugarBags.Infrastructure.Storage;

/// <summary>The index queue on Azure Storage Queues.</summary>
public sealed class StorageIndexQueue(QueueServiceClient service) : IIndexQueue
{
    public const string QueueName = "index-photo";
    public const string PoisonQueueName = "index-photo-poison";

    private readonly QueueClient _queue = service.GetQueueClient(QueueName);
    private readonly QueueClient _poison = service.GetQueueClient(PoisonQueueName);

    private sealed record Body(Guid PhotoId);

    public async Task EnsureCreatedAsync(CancellationToken cancellationToken = default)
    {
        await _queue.CreateIfNotExistsAsync(cancellationToken: cancellationToken);
        await _poison.CreateIfNotExistsAsync(cancellationToken: cancellationToken);
    }

    public async Task EnqueueAsync(Guid photoId, CancellationToken cancellationToken = default) =>
        // No expiry: a photo must not silently stay unindexed after a long outage.
        await _queue.SendMessageAsync(
            Serialize(photoId), timeToLive: TimeSpan.FromSeconds(-1), cancellationToken: cancellationToken);

    public async Task<IndexPhotoMessage?> ReceiveAsync(TimeSpan hideFor, CancellationToken cancellationToken = default)
    {
        while (true)
        {
            QueueMessage? message;
            // The worker asks every few seconds; recorded, these calls would be most of the telemetry.
            using (SuppressInstrumentationScope.Begin())
            {
                message = (await _queue.ReceiveMessageAsync(hideFor, cancellationToken)).Value;
            }

            if (message is null)
            {
                return null;
            }

            if (PhotoId(message.Body.ToString()) is { } photoId)
            {
                return new IndexPhotoMessage(photoId, message.MessageId, message.PopReceipt, message.DequeueCount);
            }

            // Something this app did not write; it would fail forever.
            await _poison.SendMessageAsync(
                message.Body.ToString(), timeToLive: TimeSpan.FromSeconds(-1), cancellationToken: cancellationToken);
            await _queue.DeleteMessageAsync(message.MessageId, message.PopReceipt, cancellationToken);
        }
    }

    public async Task CompleteAsync(IndexPhotoMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        await _queue.DeleteMessageAsync(message.MessageId, message.Receipt, cancellationToken);
    }

    public async Task PostponeAsync(IndexPhotoMessage message, TimeSpan delay, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        await _queue.UpdateMessageAsync(
            message.MessageId, message.Receipt, visibilityTimeout: delay, cancellationToken: cancellationToken);
    }

    public async Task MoveToPoisonAsync(IndexPhotoMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        await _poison.SendMessageAsync(
            Serialize(message.PhotoId), timeToLive: TimeSpan.FromSeconds(-1), cancellationToken: cancellationToken);
        await CompleteAsync(message, cancellationToken);
    }

    private static string Serialize(Guid photoId) => JsonSerializer.Serialize(new Body(photoId));

    private static Guid? PhotoId(string body)
    {
        try
        {
            var parsed = JsonSerializer.Deserialize<Body>(body);
            return parsed is null || parsed.PhotoId == Guid.Empty ? null : parsed.PhotoId;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
