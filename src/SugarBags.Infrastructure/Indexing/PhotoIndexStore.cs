using Microsoft.EntityFrameworkCore;
using SugarBags.Application.Indexing;
using SugarBags.Domain;
using SugarBags.Infrastructure.DuplicateDetection;
using SugarBags.Infrastructure.Persistence;

namespace SugarBags.Infrastructure.Indexing;

/// <summary>
/// Indexing runs for all users, including photos of soft-deleted items (which can be restored),
/// so every query here switches the query filters off.
/// </summary>
public sealed class PhotoIndexStore(SugarBagsDbContext context, KeypointCache keypoints) : IPhotoIndexStore
{
    public async Task<PhotoToIndex?> FindAsync(Guid photoId, CancellationToken cancellationToken = default) =>
        await context.ItemPhotos.IgnoreQueryFilters()
            .Where(p => p.Id == photoId)
            .Select(p => new PhotoToIndex(p.Id, p.ItemId, p.OriginalBlob, p.Corners))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> SaveAsync(Guid photoId, IndexedPhoto result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        context.ChangeTracker.Clear();
        var photo = await context.ItemPhotos.IgnoreQueryFilters()
            .SingleOrDefaultAsync(p => p.Id == photoId, cancellationToken);
        if (photo is null)
        {
            return false;
        }

        // Embeddings of other model versions stay, so that a new model can be introduced gradually.
        var existing = await context.PhotoEmbeddings.IgnoreQueryFilters()
            .Where(e => e.PhotoId == photoId && e.ModelVersion == result.ModelVersion)
            .ToDictionaryAsync(e => e.RotationDeg, cancellationToken);
        foreach (var rotation in result.Embeddings)
        {
            if (existing.Remove(rotation.Degrees, out var row))
            {
                row.Embedding = rotation.Embedding;
            }
            else
            {
                context.PhotoEmbeddings.Add(new PhotoEmbedding
                {
                    PhotoId = photoId,
                    RotationDeg = rotation.Degrees,
                    ModelVersion = result.ModelVersion,
                    Embedding = rotation.Embedding,
                });
            }
        }

        context.PhotoEmbeddings.RemoveRange(existing.Values);
        photo.NormalizedBlob = result.NormalizedBlob;
        photo.ThumbnailBlob = result.ThumbnailBlob;
        photo.KeypointsBlob = result.KeypointsBlob;
        photo.PHash = result.PHash;
        photo.IndexStatus = IndexStatus.Indexed;

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            context.ChangeTracker.Clear();
            if (await FindAsync(photoId, cancellationToken) is null)
            {
                return false;
            }

            throw;
        }

        // The file may have been replaced under the same name.
        keypoints.Remove(result.KeypointsBlob);
        return true;
    }

    public async Task MarkFailedAsync(Guid photoId, CancellationToken cancellationToken = default) =>
        await context.ItemPhotos.IgnoreQueryFilters()
            .Where(p => p.Id == photoId)
            .ExecuteUpdateAsync(p => p.SetProperty(x => x.IndexStatus, IndexStatus.Failed), cancellationToken);

    public async Task<IReadOnlyList<Guid>> PrepareReindexAsync(CancellationToken cancellationToken = default)
    {
        await context.ItemPhotos.IgnoreQueryFilters()
            .Where(p => p.IndexStatus == IndexStatus.Failed)
            .ExecuteUpdateAsync(p => p.SetProperty(x => x.IndexStatus, IndexStatus.Pending), cancellationToken);

        return await context.ItemPhotos.IgnoreQueryFilters()
            .OrderBy(p => p.CreatedAt)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);
    }
}
