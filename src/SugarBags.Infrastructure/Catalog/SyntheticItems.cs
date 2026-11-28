using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SugarBags.Application.Storage;
using SugarBags.Application.Vision;
using SugarBags.Domain;
using SugarBags.Infrastructure.Persistence;

namespace SugarBags.Infrastructure.Catalog;

/// <summary>Made-up items for performance checks in development.</summary>
public static class SyntheticItems
{
    public const string Tag = "synthetic";

    private const int BatchSize = 1000;

    /// <summary>Distinct keypoint files; the items share them.</summary>
    private const int KeypointFiles = 500;

    private const int KeypointsPerFile = 900;
    private const int DescriptorLength = 128;

    private static readonly string[] Places =
        ["Café", "Kawiarnia", "Pasticceria", "Bäckerei", "Hotel", "Bar", "Restaurant", "Crêperie", "Cukiernia", "Brasserie"];

    private static readonly string[] Names =
    [
        "Złoty Róg", "Müller", "São Bento", "Crème de la Crème", "Łąka", "Peña", "Zur Post", "Ågren", "Dvořák", "Central",
        "Bella Vista", "Pod Lipą", "Æbleskiven", "Köln", "Montaña", "Świt", "Aurora", "Nero", "Belvedere", "Garçon",
    ];

    private static readonly string[] Countries = ["Poland", "Italy", "Spain", "France", "Germany", "Portugal", "Czechia"];

    /// <summary>Adds items to the first collection of the current user.</summary>
    /// <param name="withPhotos">
    /// Give every item an "indexed" photo with random embeddings and keypoints, so that a duplicate
    /// check has as much to do as with real photos. There are no image files behind them.
    /// </param>
    public static async Task<int> AddAsync(
        IServiceProvider services, int count, bool withPhotos = false, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<SugarBagsDbContext>();
        var collectionId = (await context.Collections.OrderBy(c => c.Id).FirstAsync(cancellationToken)).Id;

        var random = new Random(count);
        var files = withPhotos
            ? await UploadKeypointsAsync(scope.ServiceProvider.GetRequiredService<IPhotoStorage>(), random, cancellationToken)
            : [];
        var now = DateTimeOffset.UtcNow;
        string Pick(string[] values) => values[random.Next(values.Length)];

        for (var added = 0; added < count;)
        {
            for (var i = 0; i < BatchSize && added < count; i++, added++)
            {
                var name = Pick(Names);
                var item = new Item
                {
                    CollectionId = collectionId,
                    Name = $"{Pick(Places)} {name} #{added + 1}",
                    Brand = name,
                    Country = Pick(Countries),
                    Tags = Tag,
                    CreatedAt = now - TimeSpan.FromMinutes(count - added),
                };
                if (withPhotos)
                {
                    item.Photos.Add(Photo(files[added % files.Count], random));
                }

                context.Items.Add(item);
            }

            await context.SaveChangesAsync(cancellationToken);
            context.ChangeTracker.Clear();
        }

        // Fresh statistics, so that the database plans queries as it would after a while.
        await context.Database.ExecuteSqlRawAsync("ANALYZE", cancellationToken);
        return count;
    }

    private static ItemPhoto Photo(string keypoints, Random random)
    {
        var photo = new ItemPhoto
        {
            OriginalBlob = "synthetic/none.jpg",
            KeypointsBlob = keypoints,
            IndexStatus = IndexStatus.Indexed,
        };
        foreach (var rotation in new[] { 0, 180 })
        {
            var vector = new float[EmbeddingModel.Dimensions];
            for (var i = 0; i < vector.Length; i++)
            {
                vector[i] = (float)(random.NextDouble() - 0.5);
            }

            var norm = MathF.Sqrt(vector.Sum(v => v * v));
            photo.Embeddings.Add(new PhotoEmbedding
            {
                RotationDeg = rotation,
                ModelVersion = EmbeddingModel.Version,
                Embedding = vector.Select(v => v / norm).ToArray(),
            });
        }

        return photo;
    }

    private static async Task<List<string>> UploadKeypointsAsync(
        IPhotoStorage storage, Random random, CancellationToken cancellationToken)
    {
        var names = new List<string>(KeypointFiles);
        for (var file = 0; file < KeypointFiles; file++)
        {
            var positions = new float[KeypointsPerFile * 2];
            for (var i = 0; i < positions.Length; i++)
            {
                positions[i] = (float)(random.NextDouble() * 1000);
            }

            var descriptors = new byte[KeypointsPerFile * DescriptorLength];
            random.NextBytes(descriptors);
            var name = $"synthetic/{file}.bin";
            using var content = new MemoryStream(new ImageFeatures(positions, descriptors, DescriptorLength).Serialize());
            await storage.UploadAsync(
                PhotoContainer.Keypoints, name, content, "application/octet-stream", cancellationToken);
            names.Add(name);
        }

        return names;
    }
}
