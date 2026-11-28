using System.Net;
using Azure.Storage.Blobs;
using Azure.Storage.Queues;
using Microsoft.Extensions.DependencyInjection;
using SugarBags.Application.Indexing;
using SugarBags.Application.Storage;
using SugarBags.Infrastructure.Storage;

namespace SugarBags.Infrastructure.Tests;

[Collection(InfrastructureCollection.Name)]
public class StorageTests(InfrastructureFixture fixture)
{
    private static readonly HttpClient Http = new();
    private static readonly byte[] Content = [1, 2, 3, 4, 5];

    private IPhotoStorage Photos => fixture.Services.GetRequiredService<IPhotoStorage>();

    private IIndexQueue Queue => fixture.Services.GetRequiredService<IIndexQueue>();

    private QueueClient RawQueue(string name) =>
        fixture.Services.GetRequiredService<QueueServiceClient>().GetQueueClient(name);

    private async Task<string> UploadAsync(PhotoContainer container = PhotoContainer.Originals)
    {
        var name = $"{Guid.NewGuid():N}/photo.jpg";
        await Photos.UploadAsync(container, name, new MemoryStream(Content), "image/jpeg");
        return name;
    }

    [Theory]
    [InlineData(PhotoContainer.Originals)]
    [InlineData(PhotoContainer.Normalized)]
    [InlineData(PhotoContainer.Thumbnails)]
    [InlineData(PhotoContainer.Keypoints)]
    [InlineData(PhotoContainer.Queries)]
    public async Task FilesCanBeStoredReadReplacedAndDeleted(PhotoContainer container)
    {
        var name = await UploadAsync(container);
        Assert.Equal(Content, await Photos.DownloadAsync(container, name));

        await Photos.UploadAsync(container, name, new MemoryStream([9]), "image/jpeg");
        Assert.Equal([9], await Photos.DownloadAsync(container, name));

        Assert.True(await Photos.DeleteAsync(container, name));
        Assert.False(await Photos.DeleteAsync(container, name));
        await Assert.ThrowsAsync<FileNotFoundException>(() => Photos.DownloadAsync(container, name));
    }

    [Fact]
    public async Task ReadAddressAllowsReadingThatFileAndNothingElse()
    {
        var name = await UploadAsync();

        var url = await Photos.GetReadUrlAsync(PhotoContainer.Originals, name);

        using var response = await Http.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/jpeg", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Content, await response.Content.ReadAsByteArrayAsync());

        // Without the signature the file is private, and the signature does not allow writing.
        using var unsigned = await Http.GetAsync(new Uri(url.GetLeftPart(UriPartial.Path)));
        Assert.False(unsigned.IsSuccessStatusCode);
        using var delete = await Http.DeleteAsync(url);
        Assert.False(delete.IsSuccessStatusCode);
        var other = await UploadAsync();
        var swapped = new UriBuilder(await Photos.GetReadUrlAsync(PhotoContainer.Originals, other)) { Query = url.Query }.Uri;
        using var wrongFile = await Http.GetAsync(swapped);
        Assert.Equal(HttpStatusCode.Forbidden, wrongFile.StatusCode);
    }

    [Fact]
    public async Task ReadAddressExpires()
    {
        var name = await UploadAsync();
        var anHourAgo = new FixedTime(DateTimeOffset.UtcNow.AddHours(-1));
        using var storage = new BlobPhotoStorage(
            fixture.Services.GetRequiredService<BlobServiceClient>(),
            fixture.Services.GetRequiredService<StorageOptions>(),
            anHourAgo);

        using var response = await Http.GetAsync(await storage.GetReadUrlAsync(PhotoContainer.Originals, name));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task QueuedPhotoIsReceivedOnceAndCanBeCompleted()
    {
        await RawQueue(StorageIndexQueue.QueueName).ClearMessagesAsync();
        var photo = Guid.NewGuid();
        await Queue.EnqueueAsync(photo);

        var message = await Queue.ReceiveAsync(TimeSpan.FromMinutes(1));

        Assert.NotNull(message);
        Assert.Equal(photo, message.PhotoId);
        Assert.Equal(1, message.Attempt);
        Assert.Null(await Queue.ReceiveAsync(TimeSpan.FromMinutes(1)));
        await Queue.CompleteAsync(message);
        Assert.Equal(0, (await RawQueue(StorageIndexQueue.QueueName).GetPropertiesAsync()).Value.ApproximateMessagesCount);
    }

    [Fact]
    public async Task PostponedMessageComesBack()
    {
        await RawQueue(StorageIndexQueue.QueueName).ClearMessagesAsync();
        await Queue.EnqueueAsync(Guid.NewGuid());
        var first = (await Queue.ReceiveAsync(TimeSpan.FromMinutes(1)))!;

        await Queue.PostponeAsync(first, TimeSpan.Zero);
        var second = await Queue.ReceiveAsync(TimeSpan.FromMinutes(1));

        Assert.NotNull(second);
        Assert.Equal(first.PhotoId, second.PhotoId);
        Assert.Equal(2, second.Attempt);
        await Queue.CompleteAsync(second);
    }

    [Fact]
    public async Task FailingAndUnreadableMessagesEndInThePoisonQueue()
    {
        var queue = RawQueue(StorageIndexQueue.QueueName);
        var poison = RawQueue(StorageIndexQueue.PoisonQueueName);
        await queue.ClearMessagesAsync();
        await poison.ClearMessagesAsync();
        await queue.SendMessageAsync("not a request");

        Assert.Null(await Queue.ReceiveAsync(TimeSpan.FromMinutes(1)));

        await Queue.EnqueueAsync(Guid.NewGuid());
        await Queue.MoveToPoisonAsync((await Queue.ReceiveAsync(TimeSpan.FromMinutes(1)))!);

        Assert.Equal(0, (await queue.GetPropertiesAsync()).Value.ApproximateMessagesCount);
        Assert.Equal(2, (await poison.GetPropertiesAsync()).Value.ApproximateMessagesCount);
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData(null, "https://account.blob.core.windows.net", null)]
    public void StorageMustBeConfigured(string? connectionString, string? blobs, string? queues)
    {
        var options = new StorageOptions
        {
            ConnectionString = connectionString,
            BlobServiceUri = blobs is null ? null : new Uri(blobs),
            QueueServiceUri = queues is null ? null : new Uri(queues),
        };

        Assert.Throws<InvalidOperationException>(options.Validate);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
