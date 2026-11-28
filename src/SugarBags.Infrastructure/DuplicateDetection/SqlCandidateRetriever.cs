using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pgvector;
using SugarBags.Application.DuplicateDetection;
using SugarBags.Application.Identity;
using SugarBags.Application.Vision;
using SugarBags.Infrastructure.Persistence;

namespace SugarBags.Infrastructure.DuplicateDetection;

/// <summary>
/// The shortlist from the database: nearest photos by cosine distance (brute force, no vector
/// index, architecture §8.1) and most similar names by trigrams. The SQL is not covered by the
/// query filters, so every statement restricts itself to the current user's undeleted items.
/// Use one instance per check.
/// </summary>
public sealed partial class SqlCandidateRetriever(
    SugarBagsDbContext context,
    ICurrentUser currentUser,
    IImageEmbedder embedder,
    KeypointCache keypoints,
    ILogger<SqlCandidateRetriever> logger)
    : ICandidateRetriever
{
    /// <summary>Keypoint files loaded at the same time.</summary>
    private const int ParallelLoads = 8;

    private readonly Dictionary<Guid, List<ImageFeatures>> _features = [];

    private sealed record SimilarityRow(Guid ItemId, double Similarity);

    public async Task<IReadOnlyList<RetrievedCandidate>> RetrieveAsync(
        CandidateQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var user = currentUser.UserId;
        var vector = query.Embedding is null ? null : new Vector(query.Embedding);

        var visual = vector is null
            ? []
            : await NearestPhotosAsync(user, vector, query.VisualCount, cancellationToken);
        var text = query.Name is null
            ? []
            : await SimilarNamesAsync(user, query.Name, query.TextCount, cancellationToken);

        // Every candidate gets both values, whichever search found it.
        var photoOnly = visual.Keys.Where(id => !text.ContainsKey(id)).ToArray();
        if (query.Name is not null && photoOnly.Length > 0)
        {
            foreach (var row in await NameSimilarityAsync(user, query.Name, photoOnly, cancellationToken))
            {
                text[row.ItemId] = row.Similarity;
            }
        }

        var nameOnly = text.Keys.Where(id => !visual.ContainsKey(id)).ToArray();
        if (vector is not null && nameOnly.Length > 0)
        {
            foreach (var row in await PhotoSimilarityAsync(user, vector, nameOnly, cancellationToken))
            {
                visual[row.ItemId] = row.Similarity;
            }
        }

        if (visual.Count > 0)
        {
            await LoadFeaturesAsync(visual.Keys.ToArray(), cancellationToken);
        }

        return visual.Keys.Union(text.Keys)
            .Select(id => new RetrievedCandidate(
                id,
                visual.TryGetValue(id, out var v) ? v : null,
                text.GetValueOrDefault(id)))
            .ToList();
    }

    public Task<IReadOnlyList<ImageFeatures>> GetFeaturesAsync(Guid itemId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ImageFeatures>>(_features.GetValueOrDefault(itemId) ?? []);

    private async Task<Dictionary<Guid, double>> NearestPhotosAsync(
        Guid user, Vector vector, int count, CancellationToken cancellationToken)
    {
        // An item counts with its closest photo and rotation.
        var rows = await context.Database.SqlQuery<SimilarityRow>($"""
                SELECT p."ItemId" AS "ItemId", 1 - MIN(e."Embedding" <=> {vector}) AS "Similarity"
                FROM "PhotoEmbeddings" e
                JOIN "ItemPhotos" p ON p."Id" = e."PhotoId"
                JOIN "Items" i ON i."Id" = p."ItemId"
                JOIN "Collections" c ON c."Id" = i."CollectionId"
                WHERE c."OwnerId" = {user} AND i."DeletedAt" IS NULL AND e."ModelVersion" = {embedder.ModelVersion}
                GROUP BY p."ItemId"
                ORDER BY "Similarity" DESC
                LIMIT {count}
                """)
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.ItemId, r => r.Similarity);
    }

    private async Task<List<SimilarityRow>> PhotoSimilarityAsync(
        Guid user, Vector vector, Guid[] items, CancellationToken cancellationToken) =>
        await context.Database.SqlQuery<SimilarityRow>($"""
                SELECT p."ItemId" AS "ItemId", 1 - MIN(e."Embedding" <=> {vector}) AS "Similarity"
                FROM "PhotoEmbeddings" e
                JOIN "ItemPhotos" p ON p."Id" = e."PhotoId"
                JOIN "Items" i ON i."Id" = p."ItemId"
                JOIN "Collections" c ON c."Id" = i."CollectionId"
                WHERE c."OwnerId" = {user} AND i."DeletedAt" IS NULL AND e."ModelVersion" = {embedder.ModelVersion}
                    AND i."Id" = ANY({items})
                GROUP BY p."ItemId"
                """)
            .ToListAsync(cancellationToken);

    /// <summary>
    /// The most similar names, or texts read from photos (none yet). The "%" operator lets the
    /// trigram indexes do the work; it drops similarities below 0.3, which is less than the lowest
    /// score a name-only match is shown with.
    /// </summary>
    private async Task<Dictionary<Guid, double>> SimilarNamesAsync(
        Guid user, string name, int count, CancellationToken cancellationToken)
    {
        var rows = await context.Database.SqlQuery<SimilarityRow>($"""
                SELECT i."Id" AS "ItemId", CAST(GREATEST(
                    similarity(lower(immutable_unaccent(i."Name")), lower(immutable_unaccent({name}))),
                    COALESCE(similarity(lower(immutable_unaccent(i."OcrText")), lower(immutable_unaccent({name}))), 0)
                    ) AS double precision) AS "Similarity"
                FROM "Items" i
                JOIN "Collections" c ON c."Id" = i."CollectionId"
                WHERE c."OwnerId" = {user} AND i."DeletedAt" IS NULL
                    AND (lower(immutable_unaccent(i."Name")) % lower(immutable_unaccent({name}))
                        OR lower(immutable_unaccent(i."OcrText")) % lower(immutable_unaccent({name})))
                ORDER BY "Similarity" DESC, i."Id"
                LIMIT {count}
                """)
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.ItemId, r => r.Similarity);
    }

    private async Task<List<SimilarityRow>> NameSimilarityAsync(
        Guid user, string name, Guid[] items, CancellationToken cancellationToken) =>
        await context.Database.SqlQuery<SimilarityRow>($"""
                SELECT i."Id" AS "ItemId", CAST(GREATEST(
                    similarity(lower(immutable_unaccent(i."Name")), lower(immutable_unaccent({name}))),
                    COALESCE(similarity(lower(immutable_unaccent(i."OcrText")), lower(immutable_unaccent({name}))), 0)
                    ) AS double precision) AS "Similarity"
                FROM "Items" i
                JOIN "Collections" c ON c."Id" = i."CollectionId"
                WHERE c."OwnerId" = {user} AND i."DeletedAt" IS NULL AND i."Id" = ANY({items})
                """)
            .ToListAsync(cancellationToken);

    /// <summary>Loads the candidates' keypoint files ahead of verification, several at a time.</summary>
    private async Task LoadFeaturesAsync(Guid[] items, CancellationToken cancellationToken)
    {
        var files = await context.ItemPhotos.AsNoTracking()
            .Where(p => items.Contains(p.ItemId) && p.KeypointsBlob != null)
            .Select(p => new { p.ItemId, Name = p.KeypointsBlob! })
            .ToListAsync(cancellationToken);

        var loaded = new (Guid ItemId, ImageFeatures? Features)[files.Count];
        await Parallel.ForAsync(
            0,
            files.Count,
            new ParallelOptions { MaxDegreeOfParallelism = ParallelLoads, CancellationToken = cancellationToken },
            async (i, token) =>
            {
                try
                {
                    loaded[i] = (files[i].ItemId, await keypoints.GetAsync(files[i].Name, token));
                }
                catch (InvalidDataException exception)
                {
                    // One damaged file must not stop the check; indexing the photo again repairs it.
                    LogDamaged(exception, files[i].Name);
                }
            });

        foreach (var (itemId, features) in loaded)
        {
            if (features is null)
            {
                continue;
            }

            if (!_features.TryGetValue(itemId, out var list))
            {
                _features[itemId] = list = [];
            }

            list.Add(features);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Keypoint file {Name} is damaged and was ignored")]
    private partial void LogDamaged(Exception exception, string name);
}
