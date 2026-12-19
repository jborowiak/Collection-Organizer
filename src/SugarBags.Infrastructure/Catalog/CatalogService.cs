using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using SugarBags.Application.Catalog;
using SugarBags.Application.Identity;
using SugarBags.Application.Indexing;
using SugarBags.Application.Storage;
using SugarBags.Countries;
using SugarBags.Domain;
using SugarBags.Infrastructure.Persistence;

namespace SugarBags.Infrastructure.Catalog;

/// <summary>
/// The catalog on the database and blob storage. Every read goes through the query filters, which
/// is what keeps users apart; writes start from such a read.
/// </summary>
public sealed partial class CatalogService(
    SugarBagsDbContext context,
    ICurrentUser currentUser,
    IPhotoStorage storage,
    IIndexQueue queue,
    ILogger<CatalogService> logger)
    : ICatalogService
{
    private const string LikeEscape = "\\";

    public async Task<ItemPage> ListAsync(ItemQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfLessThan(query.Page, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(query.PageSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(query.PageSize, ItemQuery.MaxPageSize);

        var items = context.Items.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Name))
        {
            // The same expression as the trigram index, so that the database can use it.
            var pattern = $"%{EscapeLike(query.Name.Trim())}%";
            items = items.Where(i => EF.Functions.Like(
                SugarBagsDbContext.ImmutableUnaccent(i.Name).ToLower(),
                SugarBagsDbContext.ImmutableUnaccent(pattern).ToLower(),
                LikeEscape));
        }

        if (query.HasPhoto is { } hasPhoto)
        {
            items = items.Where(i => i.Photos.Any() == hasPhoto);
        }

        if (query.Country == ItemQuery.NoCountry)
        {
            items = items.Where(i => i.CountryCode == null);
        }
        else if (query.Country is not null)
        {
            var code = query.Country;
            items = items.Where(i => i.CountryCode == code);
        }

        var total = await items.CountAsync(cancellationToken);

        // The id makes the order, and therefore the pages, stable.
        var ordered = query.Sort switch
        {
            ItemSort.Name => items.OrderBy(i => SugarBagsDbContext.ImmutableUnaccent(i.Name).ToLower()).ThenBy(i => i.Id),
            ItemSort.Oldest => items.OrderBy(i => i.CreatedAt).ThenBy(i => i.Id),
            _ => items.OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id),
        };

        var skip = (long)(query.Page - 1) * query.PageSize;
        var rows = skip >= total
            ? []
            : await ordered
                .Skip((int)skip)
                .Take(query.PageSize)
                .Select(i => new
                {
                    i.Id,
                    i.Name,
                    i.CreatedAt,
                    PhotoCount = i.Photos.Count,
                    Thumbnail = i.Photos
                        .Where(p => p.ThumbnailBlob != null)
                        .OrderBy(p => p.Side == PhotoSide.Front ? 0 : 1)
                        .ThenBy(p => p.CreatedAt)
                        .Select(p => p.ThumbnailBlob)
                        .FirstOrDefault(),
                })
                .ToListAsync(cancellationToken);

        var summaries = new List<ItemSummary>(rows.Count);
        foreach (var row in rows)
        {
            summaries.Add(new ItemSummary(
                row.Id, row.Name, row.CreatedAt, row.PhotoCount,
                await UrlAsync(PhotoContainer.Thumbnails, row.Thumbnail, cancellationToken)));
        }

        return new ItemPage(summaries, total, query.Page, query.PageSize);
    }

    public async Task<ItemDetails?> GetAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        var item = await context.Items.AsNoTracking()
            .Include(i => i.Photos)
            .Include(i => i.From)
            .SingleOrDefaultAsync(i => i.Id == itemId, cancellationToken);
        if (item is null)
        {
            return null;
        }

        var photos = new List<PhotoDetails>(item.Photos.Count);
        foreach (var photo in item.Photos.OrderBy(p => SideOrder(p.Side)).ThenBy(p => p.CreatedAt).ThenBy(p => p.Id))
        {
            photos.Add(new PhotoDetails(
                photo.Id, photo.Side, photo.IndexStatus, photo.CreatedAt,
                await storage.GetReadUrlAsync(PhotoContainer.Originals, photo.OriginalBlob, cancellationToken),
                await UrlAsync(PhotoContainer.Normalized, photo.NormalizedBlob, cancellationToken),
                await UrlAsync(PhotoContainer.Thumbnails, photo.ThumbnailBlob, cancellationToken),
                await UrlAsync(PhotoContainer.Normalized, photo.UprightBlob, cancellationToken)));
        }

        return new ItemDetails(
            item.Id, item.Name, item.Description, item.CountryCode, item.City, item.YearAcquired,
            item.Tags, item.From?.Name, item.CreatedAt, photos);
    }

    public async Task<CreateItemResult> CreateAsync(
        ItemInput input, NewPhoto? photo, Guid? checkId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (photo is not null && checkId is not null)
        {
            throw new ArgumentException("Give a photo or a check, not both.", nameof(photo));
        }

        DuplicateCheck? check = null;
        if (checkId is not null)
        {
            check = await context.DuplicateChecks.SingleOrDefaultAsync(c => c.Id == checkId, cancellationToken);
            if (check is null)
            {
                return new CreateItemResult(null, "There is no such check.");
            }

            // Otherwise a repeated request would add the same bag twice.
            if (check.Decision == CheckDecision.New && check.ResultItemId is not null)
            {
                return new CreateItemResult(null, "An item was already created from this check.");
            }

            if (check.QueryBlob is not null)
            {
                photo = await QueryPhotoAsync(check, cancellationToken);
                if (photo is null)
                {
                    return new CreateItemResult(null, "The photo of this check is no longer stored; send it again.");
                }
            }
        }

        // The MVP has one collection per user.
        var collectionId = await context.Collections
            .OrderBy(c => c.Id)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The user has no collection.");

        // First, because a new person is saved on its own.
        var from = await PersonIdAsync(input.From, cancellationToken);
        var item = new Item { CollectionId = collectionId, Name = (input.Name ?? "").Trim() };
        Apply(input, item);
        item.FromPersonId = from;
        context.Items.Add(item);
        if (check is not null)
        {
            check.Decision = CheckDecision.New;
            check.ResultItemId = item.Id;
        }

        if (photo is null)
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        else
        {
            await SavePhotoAsync(item.Id, photo, cancellationToken);
        }

        return new CreateItemResult(item.Id);
    }

    public async Task<bool> UpdateAsync(Guid itemId, ItemInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        // Before the item is tracked: a new person is saved on its own.
        if (!await context.Items.AnyAsync(i => i.Id == itemId, cancellationToken))
        {
            return false;
        }

        var from = await PersonIdAsync(input.From, cancellationToken);
        var item = await context.Items.SingleOrDefaultAsync(i => i.Id == itemId, cancellationToken);
        if (item is null)
        {
            return false;
        }

        Apply(input, item);
        item.FromPersonId = from;
        await context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        var item = await context.Items
            .Include(i => i.Photos)
            .SingleOrDefaultAsync(i => i.Id == itemId, cancellationToken);
        if (item is null)
        {
            return false;
        }

        var photos = item.Photos.ToList();
        // The database removes what belongs to the item: photos, embeddings and its places in
        // earlier checks. The rows first: a left-over file is harmless, a row without its file is not.
        context.Items.Remove(item);
        await context.SaveChangesAsync(cancellationToken);

        foreach (var photo in photos)
        {
            await DeleteFilesAsync(photo);
        }

        return true;
    }

    public async Task<Guid?> AddPhotoAsync(Guid itemId, NewPhoto photo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(photo);
        return await context.Items.AnyAsync(i => i.Id == itemId, cancellationToken)
            ? await SavePhotoAsync(itemId, photo, cancellationToken)
            : null;
    }

    public async Task<bool> DeletePhotoAsync(Guid photoId, CancellationToken cancellationToken = default)
    {
        var photo = await context.ItemPhotos.SingleOrDefaultAsync(p => p.Id == photoId, cancellationToken);
        if (photo is null)
        {
            return false;
        }

        // The row first: a left-over file is harmless, a row without its file is not.
        context.ItemPhotos.Remove(photo);
        await context.SaveChangesAsync(cancellationToken);

        await DeleteFilesAsync(photo);
        return true;
    }

    public async Task<IReadOnlyList<CountryCount>> ListCountriesAsync(CancellationToken cancellationToken = default)
    {
        var counts = await context.Items.AsNoTracking()
            .GroupBy(i => i.CountryCode)
            .Select(g => new CountryCount(g.Key, g.Count()))
            .ToListAsync(cancellationToken);
        var order = CountryList.All().Select((country, index) => (country.Code, index)).ToDictionary();
        return counts
            .OrderBy(c => c.Code is null)
            .ThenBy(c => c.Code is not null && order.TryGetValue(c.Code, out var index) ? index : int.MaxValue)
            .ToList();
    }

    public async Task<CollectionStats> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var total = await context.Items.CountAsync(cancellationToken);
        var withPhotos = await context.Items.CountAsync(i => i.Photos.Any(), cancellationToken);
        var bytes = await context.Database
            .SqlQueryRaw<long>("SELECT pg_database_size(current_database()) AS \"Value\"")
            .SingleAsync(cancellationToken);
        return new CollectionStats(total, withPhotos, total == 0 ? 0 : (double)withPhotos / total, bytes);
    }

    /// <summary>
    /// The current user's person with this name, ignoring upper and lower case, added when there is none; null
    /// for no name. Call it while nothing else waits to be saved.
    /// </summary>
    private async Task<Guid?> PersonIdAsync(string? name, CancellationToken cancellationToken)
    {
        if (Optional(name) is not { } wanted)
        {
            return null;
        }

        Task<Guid?> FindAsync() => context.People
            .Where(p => p.Name.ToLower() == wanted.ToLower())
            .Select(p => (Guid?)p.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (await FindAsync() is { } existing)
        {
            return existing;
        }

        var person = new Person { OwnerId = currentUser.UserId, Name = wanted };
        context.People.Add(person);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return person.Id;
        }
        catch (DbUpdateException exception)
            when (PeopleService.IsViolation(exception, PostgresErrorCodes.UniqueViolation))
        {
            // Another request added the same name just now.
            context.Entry(person).State = EntityState.Detached;
            return await FindAsync() ?? throw new InvalidOperationException("The person could not be added.", exception);
        }
    }

    /// <summary>The stored photo of a check, or null when it has been removed.</summary>
    private async Task<NewPhoto?> QueryPhotoAsync(DuplicateCheck check, CancellationToken cancellationToken)
    {
        byte[] content;
        try
        {
            content = await storage.DownloadAsync(PhotoContainer.Queries, check.QueryBlob!, cancellationToken);
        }
        catch (FileNotFoundException)
        {
            return null;
        }

        return PhotoFile.Check(content) is { } format
            ? new NewPhoto(content, format, Side: null, check.QueryCorners)
            : null;
    }

    /// <summary>
    /// Stores the file, saves the row (with whatever else is pending in the context) and queues
    /// the photo for indexing.
    /// </summary>
    private async Task<Guid> SavePhotoAsync(Guid itemId, NewPhoto upload, CancellationToken cancellationToken)
    {
        var photo = new ItemPhoto { ItemId = itemId, Side = upload.Side, Corners = upload.Corners, OriginalBlob = "" };
        photo.OriginalBlob = $"{itemId:N}/{photo.Id:N}{upload.Format.Extension}";

        using (var content = new MemoryStream(upload.Content, writable: false))
        {
            await storage.UploadAsync(
                PhotoContainer.Originals, photo.OriginalBlob, content, upload.Format.ContentType, cancellationToken);
        }

        try
        {
            context.ItemPhotos.Add(photo);
            await context.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await TryDeleteAsync(PhotoContainer.Originals, photo.OriginalBlob);
            throw;
        }

        try
        {
            // The row exists now, so the request is no longer cancelled half-way.
            await queue.EnqueueAsync(photo.Id, CancellationToken.None);
        }
        catch (Exception exception)
        {
            // Failing the request would make the user add the item twice. The photo stays
            // "Pending" until it is indexed again.
            LogNotQueued(exception, photo.Id);
        }

        return photo.Id;
    }

    private async Task DeleteFilesAsync(ItemPhoto photo)
    {
        await TryDeleteAsync(PhotoContainer.Originals, photo.OriginalBlob);
        await TryDeleteAsync(PhotoContainer.Normalized, photo.NormalizedBlob);
        await TryDeleteAsync(PhotoContainer.Thumbnails, photo.ThumbnailBlob);
        await TryDeleteAsync(PhotoContainer.Normalized, photo.UprightBlob);
        await TryDeleteAsync(PhotoContainer.Keypoints, photo.KeypointsBlob);
    }

    private async Task TryDeleteAsync(PhotoContainer container, string? name)
    {
        if (name is null)
        {
            return;
        }

        try
        {
            await storage.DeleteAsync(container, name, CancellationToken.None);
        }
        catch (Exception exception)
        {
            LogFileLeftOver(exception, container, name);
        }
    }

    private async Task<Uri?> UrlAsync(PhotoContainer container, string? name, CancellationToken cancellationToken) =>
        name is null ? null : await storage.GetReadUrlAsync(container, name, cancellationToken);

    private static int SideOrder(PhotoSide? side) => side switch
    {
        PhotoSide.Front => 0,
        PhotoSide.Back => 1,
        _ => 2,
    };

    private static void Apply(ItemInput input, Item item)
    {
        item.Name = (input.Name ?? "").Trim();
        item.Description = Optional(input.Description);
        item.CountryCode = Optional(input.CountryCode);
        item.City = Optional(input.City);
        item.YearAcquired = input.YearAcquired;
        item.Tags = Optional(input.Tags);
    }

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>The characters with a meaning in LIKE, taken literally.</summary>
    private static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    [LoggerMessage(LogLevel.Error, "Photo {PhotoId} was stored but could not be queued for indexing")]
    private partial void LogNotQueued(Exception exception, Guid photoId);

    [LoggerMessage(LogLevel.Warning, "Could not delete file {Name} from {Container}")]
    private partial void LogFileLeftOver(Exception exception, PhotoContainer container, string name);
}
