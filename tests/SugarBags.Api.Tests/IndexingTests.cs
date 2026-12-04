using System.Diagnostics;
using Azure.Storage.Queues;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenCvSharp;
using SugarBags.Application.Catalog;
using SugarBags.Application.Indexing;
using SugarBags.Application.Storage;
using SugarBags.Application.Vision;
using SugarBags.Domain;
using SugarBags.Infrastructure.Storage;
using SugarBags.Worker;

namespace SugarBags.Api.Tests;

/// <summary>The API with indexing switched on and short waits. Needs the model file (tools/get-model).</summary>
public sealed class IndexingFixture : ApiFixture
{
    public const int MaxAttempts = 3;

    protected override IReadOnlyDictionary<string, string> Settings => new Dictionary<string, string>
    {
        ["Indexing:Enabled"] = "true",
        ["Indexing:MaxAttempts"] = "3",
        ["Indexing:RetryDelay"] = "00:00:02",
        ["Indexing:MaxRetryDelay"] = "00:00:04",
        ["Indexing:MinPollDelay"] = "00:00:00.100",
        ["Indexing:MaxPollDelay"] = "00:00:00.500",
    };
}

[CollectionDefinition(Name)]
public sealed class IndexingCollection : ICollectionFixture<IndexingFixture>
{
    public const string Name = "Indexing";
}

[Collection(IndexingCollection.Name)]
public class IndexingTests(IndexingFixture fixture)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);
    private static readonly HttpClient Storage = new();

    /// <summary>An elongated "printed bag" lying on a striped table.</summary>
    private static byte[] BagPhoto()
    {
        using var scene = new Mat(600, 900, MatType.CV_8UC3, new Scalar(60, 55, 50));
        for (var x = 0; x < 900; x += 14)
        {
            Cv2.Line(scene, new Point(x, 0), new Point(x + 40, 600), new Scalar(80, 75, 65), 3);
        }

        Cv2.Rectangle(scene, new Rect(150, 220, 600, 150), new Scalar(225, 235, 240), -1);
        Cv2.Rectangle(scene, new Rect(150, 220, 120, 150), new Scalar(40, 60, 170), -1);
        Cv2.PutText(scene, "CAFE CENTRAL 7", new Point(300, 310), HersheyFonts.HersheyDuplex, 1.4, new Scalar(30, 30, 30), 3);
        Cv2.Circle(scene, new Point(700, 295), 35, new Scalar(60, 140, 40), -1);
        Cv2.ImEncode(".jpg", scene, out var bytes);
        return bytes;
    }

    private async Task<ItemPhoto> StoredAsync(Guid photoId)
    {
        ItemPhoto? photo = null;
        await fixture.WithDatabaseAsync(async context => photo = await context.ItemPhotos
            .IgnoreQueryFilters().AsNoTracking().Include(p => p.Embeddings.OrderBy(e => e.RotationDeg))
            .SingleAsync(p => p.Id == photoId));
        return photo!;
    }

    private async Task<ItemPhoto> WaitForAsync(Guid photoId, Func<ItemPhoto, bool> done)
    {
        var start = Stopwatch.GetTimestamp();
        while (true)
        {
            var photo = await StoredAsync(photoId);
            if (done(photo))
            {
                return photo;
            }

            Assert.True(Stopwatch.GetElapsedTime(start) < Patience, $"Photo is still {photo.IndexStatus}.");
            await Task.Delay(100);
        }
    }

    private Task<ItemPhoto> WaitForAsync(Guid photoId, IndexStatus status) =>
        WaitForAsync(photoId, p => p.IndexStatus == status);

    private async Task<bool> QueueIsEmptyAsync()
    {
        var queue = fixture.Factory.Services.GetRequiredService<QueueServiceClient>()
            .GetQueueClient(StorageIndexQueue.QueueName);
        return (await queue.GetPropertiesAsync()).Value.ApproximateMessagesCount == 0;
    }

    private async Task WaitForEmptyQueueAsync()
    {
        var start = Stopwatch.GetTimestamp();
        while (!await QueueIsEmptyAsync())
        {
            Assert.True(Stopwatch.GetElapsedTime(start) < Patience, "The queue did not empty.");
            await Task.Delay(100);
        }
    }

    private static Mat Decode(byte[] file) => Cv2.ImDecode(file, ImreadModes.Color);

    [Fact]
    public async Task UprightBagIsShownUprightAndComparedLyingFlat()
    {
        var user = await fixture.CreateUserAsync();
        using var landscape = Decode(BagPhoto());
        using var portrait = new Mat();
        Cv2.Rotate(landscape, portrait, RotateFlags.Rotate90Clockwise);
        Cv2.ImEncode(".jpg", portrait, out var photo);

        var item = await user.CreateItemAsync("Upright", photo);
        await WaitForAsync(item.Photos[0].Id, IndexStatus.Indexed);

        var details = Assert.Single((await user.GetAsync<ItemDetails>($"/api/items/{item.Id}")).Photos);
        using var normalized = Decode(await Storage.GetByteArrayAsync(details.NormalizedUrl));
        using var upright = Decode(await Storage.GetByteArrayAsync(details.UprightUrl));
        using var thumbnail = Decode(await Storage.GetByteArrayAsync(details.ThumbnailUrl));
        Assert.True(normalized.Width > normalized.Height);
        Assert.True(upright.Height > upright.Width);
        Assert.Equal(PhotoIndexer.ThumbnailSide, thumbnail.Height);
        await WaitForEmptyQueueAsync();
    }

    [Fact]
    public async Task UploadedPhotoBecomesSearchable()
    {
        var user = await fixture.CreateUserAsync();

        var item = await user.CreateItemAsync("Bag", BagPhoto());

        var photo = await WaitForAsync(item.Photos[0].Id, IndexStatus.Indexed);
        Assert.NotNull(photo.PHash);
        Assert.Equal([0, 180], photo.Embeddings.Select(e => e.RotationDeg));
        Assert.All(photo.Embeddings, e =>
        {
            Assert.Equal(EmbeddingModel.Version, e.ModelVersion);
            Assert.Equal(1.0, Math.Sqrt(VectorMath.CosineOfNormalized(e.Embedding, e.Embedding)), 4);
        });

        var details = Assert.Single((await user.GetAsync<ItemDetails>($"/api/items/{item.Id}")).Photos);
        Assert.Equal(IndexStatus.Indexed, details.Status);
        using var normalized = Decode(await Storage.GetByteArrayAsync(details.NormalizedUrl));
        using var thumbnail = Decode(await Storage.GetByteArrayAsync(details.ThumbnailUrl));
        // The bag was cut out of the table: it is 600×150 in a 900×600 photo.
        Assert.InRange((double)normalized.Width / normalized.Height, 3.3, 4.8);
        Assert.Equal(PhotoIndexer.ThumbnailSide, thumbnail.Width);

        var storage = fixture.Factory.Services.GetRequiredService<IPhotoStorage>();
        var features = ImageFeatures.Deserialize(
            await storage.DownloadAsync(PhotoContainer.Keypoints, photo.KeypointsBlob!));
        Assert.True(features.Count > 20, $"{features.Count} keypoints");

        var summary = Assert.Single((await user.GetAsync<ItemPage>("/api/items")).Items);
        Assert.NotNull(summary.ThumbnailUrl);
        await WaitForEmptyQueueAsync();
    }

    [Fact]
    public async Task CornersOfTheUserAreUsed()
    {
        var user = await fixture.CreateUserAsync();
        var item = await user.CreateItemAsync("Bag");

        // A square part of the 900×600 photo.
        using var response = await user.Client.PostAsync($"/api/items/{item.Id}/photos", TestUser.Form(
            null, BagPhoto(), ("corners", "0,0, 0.5,0, 0.5,0.75, 0,0.75")));
        response.EnsureSuccessStatusCode();
        var id = (await user.GetAsync<ItemDetails>($"/api/items/{item.Id}")).Photos[0].Id;

        var photo = await WaitForAsync(id, IndexStatus.Indexed);

        // Square bags are stored in four rotations.
        Assert.Equal([0, 90, 180, 270], photo.Embeddings.Select(e => e.RotationDeg));
    }

    [Fact]
    public async Task FailingPhotoEndsAsFailedWithoutHoldingUpOthers()
    {
        var user = await fixture.CreateUserAsync();
        // Starts like a JPEG, so the upload accepts it, but it cannot be decoded.
        var broken = (await user.CreateItemAsync("Broken", TestUser.Jpeg())).Photos[0].Id;
        var good = (await user.CreateItemAsync("Good", BagPhoto())).Photos[0].Id;

        await WaitForAsync(good, IndexStatus.Indexed);
        // Still waiting for its retries (at least six seconds in all).
        Assert.Equal(IndexStatus.Pending, (await StoredAsync(broken)).IndexStatus);

        var failed = await WaitForAsync(broken, IndexStatus.Failed);
        Assert.Empty(failed.Embeddings);
        Assert.Null(failed.ThumbnailBlob);
        await WaitForEmptyQueueAsync();
        var poison = fixture.Factory.Services.GetRequiredService<QueueServiceClient>()
            .GetQueueClient(StorageIndexQueue.PoisonQueueName);
        var messages = (await poison.PeekMessagesAsync(32)).Value;
        Assert.Single(messages, m => m.Body.ToString().Contains(broken.ToString()));
    }

    [Fact]
    public async Task ReindexingReplacesTheResults()
    {
        var user = await fixture.CreateUserAsync();
        var id = (await user.CreateItemAsync("Bag", BagPhoto())).Photos[0].Id;
        var first = await WaitForAsync(id, IndexStatus.Indexed);
        await fixture.WithDatabaseAsync(async context =>
        {
            await context.PhotoEmbeddings.IgnoreQueryFilters()
                .Where(e => e.PhotoId == id && e.RotationDeg == 180).ExecuteDeleteAsync();
            await context.ItemPhotos.IgnoreQueryFilters().Where(p => p.Id == id)
                .ExecuteUpdateAsync(p => p.SetProperty(x => x.PHash, (long?)null));
        });

        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var queued = await Reindexing.QueueAllAsync(
                scope.ServiceProvider.GetRequiredService<IPhotoIndexStore>(),
                scope.ServiceProvider.GetRequiredService<IIndexQueue>());
            Assert.True(queued >= 1);
        }

        var again = await WaitForAsync(id, p => p.PHash is not null && p.Embeddings.Count == 2);
        Assert.Equal(first.PHash, again.PHash);
        Assert.Equal([0, 180], again.Embeddings.Select(e => e.RotationDeg));
        // The row that survived was updated, not duplicated.
        Assert.Equal(first.Embeddings[0].Id, again.Embeddings[0].Id);
    }

    [Fact]
    public async Task RequestForAMissingPhotoIsDropped()
    {
        await fixture.Factory.Services.GetRequiredService<IIndexQueue>().EnqueueAsync(Guid.NewGuid());

        await WaitForEmptyQueueAsync();
    }

    [Theory]
    [InlineData(1, 10)]
    [InlineData(2, 20)]
    [InlineData(4, 80)]
    [InlineData(100, 600)]
    public void RetryDelaysDoubleUpToALimit(long attempt, int seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), new IndexingOptions().DelayAfter(attempt));
}
