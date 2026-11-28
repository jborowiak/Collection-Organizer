using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SugarBags.Application.Catalog;
using SugarBags.Application.DuplicateDetection;
using SugarBags.Application.Storage;
using SugarBags.Application.Vision;
using SugarBags.Domain;
using SugarBags.Infrastructure.Persistence;

namespace SugarBags.Infrastructure.DuplicateDetection;

/// <summary>Runs the shared pipeline, records checks and decisions.</summary>
public sealed partial class DuplicateCheckService(
    SugarBagsDbContext context,
    DuplicateDetectionPipeline pipeline,
    IPhotoStorage storage,
    ILogger<DuplicateCheckService> logger)
    : IDuplicateCheckService
{
    public async Task<CheckResult> CheckAsync(NewPhoto? photo, string? name, CancellationToken cancellationToken = default)
    {
        var cleanName = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        var result = await RunAsync(photo, cleanName, cancellationToken);

        var collectionId = await context.Collections
            .OrderBy(c => c.Id)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The user has no collection.");
        var check = new DuplicateCheck { CollectionId = collectionId, QueryName = cleanName };

        if (photo is not null)
        {
            // Kept for a few days, in case the bag turns out to be new and is added.
            check.QueryBlob = $"{check.Id:N}{photo.Format.Extension}";
            check.QueryCorners = photo.Corners;
            using var content = new MemoryStream(photo.Content, writable: false);
            await storage.UploadAsync(
                PhotoContainer.Queries, check.QueryBlob, content, photo.Format.ContentType, cancellationToken);
        }

        var matches = await DescribeAsync(result.Candidates, cancellationToken);
        foreach (var match in matches)
        {
            var scored = result.Candidates.First(c => c.ItemId == match.ItemId);
            check.Candidates.Add(new CheckCandidate
            {
                CheckId = check.Id,
                ItemId = match.ItemId,
                Rank = match.Rank,
                VisualScore = scored.Signals.VisualSimilarity,
                Inliers = scored.Signals.Inliers,
                TextScore = scored.Signals.TextSimilarity,
                FinalScore = scored.Score,
                MatchMode = scored.Mode,
            });
        }

        context.DuplicateChecks.Add(check);
        await context.SaveChangesAsync(cancellationToken);
        return new CheckResult(check.Id, matches);
    }

    public async Task<IReadOnlyList<MatchedItem>> SearchByPhotoAsync(
        NewPhoto photo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(photo);
        var result = await RunAsync(photo, null, cancellationToken);
        return await DescribeAsync(result.Candidates, cancellationToken);
    }

    public async Task<DecisionOutcome> DecideAsync(
        Guid checkId, CheckDecision decision, Guid? itemId, CancellationToken cancellationToken = default)
    {
        var check = await context.DuplicateChecks.SingleOrDefaultAsync(c => c.Id == checkId, cancellationToken);
        if (check is null)
        {
            return DecisionOutcome.CheckNotFound;
        }

        if (itemId is not null && !await context.Items.AnyAsync(i => i.Id == itemId, cancellationToken))
        {
            return DecisionOutcome.ItemNotFound;
        }

        // The item created from a check stays recorded when "new" is confirmed afterwards.
        check.ResultItemId = itemId ?? (check.Decision == decision ? check.ResultItemId : null);
        check.Decision = decision;
        await context.SaveChangesAsync(cancellationToken);
        return DecisionOutcome.Saved;
    }

    private async Task<DuplicateCheckResult> RunAsync(NewPhoto? photo, string? name, CancellationToken cancellationToken)
    {
        var corners = photo?.Corners?.Chunk(2).Select(p => new ImagePoint(p[0], p[1])).ToList();
        var result = await pipeline.CheckAsync(
            new DuplicateCheckRequest(photo?.Content, name, corners), cancellationToken);
        var t = result.Timings;
        LogTimings(
            (long)t.Total.TotalMilliseconds, (long)t.Preparation.TotalMilliseconds,
            (long)t.Retrieval.TotalMilliseconds, (long)t.Extraction.TotalMilliseconds,
            (long)t.Verification.TotalMilliseconds, t.VerifiedCandidates);
        return result;
    }

    private async Task<List<MatchedItem>> DescribeAsync(
        IReadOnlyList<ScoredCandidate> candidates, CancellationToken cancellationToken)
    {
        var ids = candidates.Select(c => c.ItemId).ToArray();
        var items = await context.Items.AsNoTracking()
            .Where(i => ids.Contains(i.Id))
            .Select(i => new
            {
                i.Id,
                i.Name,
                Thumbnail = i.Photos
                    .Where(p => p.ThumbnailBlob != null)
                    .OrderBy(p => p.Side == PhotoSide.Front ? 0 : 1)
                    .ThenBy(p => p.CreatedAt)
                    .Select(p => p.ThumbnailBlob)
                    .FirstOrDefault(),
            })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var matches = new List<MatchedItem>(candidates.Count);
        foreach (var candidate in candidates)
        {
            // An item deleted while the check ran is left out.
            if (!items.TryGetValue(candidate.ItemId, out var item))
            {
                continue;
            }

            var thumbnail = item.Thumbnail is null
                ? null
                : await storage.GetReadUrlAsync(PhotoContainer.Thumbnails, item.Thumbnail, cancellationToken);
            matches.Add(new MatchedItem(
                item.Id, item.Name, matches.Count + 1, candidate.Tier, candidate.Mode, candidate.Score, thumbnail));
        }

        return matches;
    }

    [LoggerMessage(LogLevel.Information, "Duplicate check took {Total} ms (preparation {Preparation}, retrieval {Retrieval}, features {Extraction}, verification {Verification} for {Verified} candidates)")]
    private partial void LogTimings(long total, long preparation, long retrieval, long extraction, long verification, int verified);
}
