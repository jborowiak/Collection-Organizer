using Microsoft.EntityFrameworkCore;
using Pgvector;
using SugarBags.Application.Identity;
using SugarBags.Domain;

namespace SugarBags.Infrastructure.Persistence;

/// <summary>
/// The data model of architecture §6. Every query sees only the current user's data and no
/// soft-deleted items; background work that has no user uses <c>IgnoreQueryFilters</c>.
/// Writes are not filtered: the caller checks that it owns what it writes to.
/// </summary>
public sealed class SugarBagsDbContext(DbContextOptions<SugarBagsDbContext> options, ICurrentUser currentUser)
    : DbContext(options)
{
    /// <summary>Names of the query filters, to switch off one of them.</summary>
    public const string OwnershipFilter = "Ownership";

    public const string SoftDeleteFilter = "SoftDelete";

    public DbSet<User> Users => Set<User>();

    public DbSet<Collection> Collections => Set<Collection>();

    public DbSet<Item> Items => Set<Item>();

    public DbSet<Person> People => Set<Person>();

    public DbSet<ItemPhoto> ItemPhotos => Set<ItemPhoto>();

    public DbSet<PhotoEmbedding> PhotoEmbeddings => Set<PhotoEmbedding>();

    public DbSet<DuplicateCheck> DuplicateChecks => Set<DuplicateCheck>();

    public DbSet<CheckCandidate> CheckCandidates => Set<CheckCandidate>();

    // Read by the filters when a query runs; EF Core sends it as a parameter.
    private Guid CurrentUserId => currentUser.UserId;

    /// <summary>
    /// The database function <c>immutable_unaccent</c>, for use in queries only. The name indexes
    /// are built on <c>lower(immutable_unaccent(column))</c>; a query must use the same expression.
    /// </summary>
    public static string ImmutableUnaccent(string text) =>
        throw new NotSupportedException("Only usable inside a database query.");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("vector");
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.HasPostgresExtension("unaccent");

        modelBuilder.HasDbFunction(
                typeof(SugarBagsDbContext).GetMethod(nameof(ImmutableUnaccent), [typeof(string)])!)
            .HasName("immutable_unaccent");

        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.ExternalId).HasMaxLength(200);
            user.HasIndex(u => u.ExternalId).IsUnique();
        });

        // A unique index on ("OwnerId", lower("Name")) comes with the migration.
        modelBuilder.Entity<Person>(person =>
        {
            person.Property(p => p.Name).HasMaxLength(Person.NameMaxLength);
            person.HasOne(p => p.Owner).WithMany().HasForeignKey(p => p.OwnerId);
            person.HasQueryFilter(OwnershipFilter, p => p.OwnerId == CurrentUserId);
        });

        modelBuilder.Entity<Collection>(collection =>
        {
            collection.HasOne(c => c.Owner).WithMany(u => u.Collections).HasForeignKey(c => c.OwnerId);
            collection.HasQueryFilter(OwnershipFilter, c => c.OwnerId == CurrentUserId);
        });

        modelBuilder.Entity<Item>(item =>
        {
            item.Property(i => i.Name).HasMaxLength(Item.NameMaxLength);
            item.Property(i => i.CopiesOwned).HasDefaultValue(1).HasSentinel(1);
            item.HasOne(i => i.Collection).WithMany(c => c.Items).HasForeignKey(i => i.CollectionId);
            item.HasIndex(i => new { i.CollectionId, i.CreatedAt });
            item.HasOne(i => i.From).WithMany().HasForeignKey(i => i.FromPersonId).OnDelete(DeleteBehavior.Restrict);
            item.HasQueryFilter(OwnershipFilter, i => i.Collection!.OwnerId == CurrentUserId);
            item.HasQueryFilter(SoftDeleteFilter, i => i.DeletedAt == null);
        });

        modelBuilder.Entity<ItemPhoto>(photo =>
        {
            photo.Property(p => p.Side).HasConversion<string>().HasMaxLength(16);
            photo.Property(p => p.IndexStatus).HasConversion<string>().HasMaxLength(16);
            photo.HasOne(p => p.Item).WithMany(i => i.Photos).HasForeignKey(p => p.ItemId);
            photo.HasQueryFilter(OwnershipFilter, p => p.Item!.Collection!.OwnerId == CurrentUserId);
            photo.HasQueryFilter(SoftDeleteFilter, p => p.Item!.DeletedAt == null);
        });

        modelBuilder.Entity<PhotoEmbedding>(embedding =>
        {
            // No vector index in the MVP (architecture §8.1).
            embedding.Property(e => e.Embedding)
                .HasConversion(v => new Vector(v), v => v.ToArray())
                .HasColumnType($"vector({EmbeddingModel.Dimensions})")
                .Metadata.SetValueComparer(FloatArrayComparer.Instance);
            embedding.Property(e => e.ModelVersion).HasMaxLength(100);
            embedding.HasOne(e => e.Photo).WithMany(p => p.Embeddings).HasForeignKey(e => e.PhotoId);
            embedding.HasIndex(e => new { e.PhotoId, e.ModelVersion, e.RotationDeg }).IsUnique();
            embedding.HasQueryFilter(OwnershipFilter, e => e.Photo!.Item!.Collection!.OwnerId == CurrentUserId);
            embedding.HasQueryFilter(SoftDeleteFilter, e => e.Photo!.Item!.DeletedAt == null);
        });

        modelBuilder.Entity<DuplicateCheck>(check =>
        {
            check.Property(c => c.QueryName).HasMaxLength(Item.NameMaxLength);
            check.Property(c => c.Decision).HasConversion<string>().HasMaxLength(16);
            check.HasOne(c => c.Collection).WithMany().HasForeignKey(c => c.CollectionId);
            check.HasOne(c => c.ResultItem).WithMany().HasForeignKey(c => c.ResultItemId)
                .OnDelete(DeleteBehavior.SetNull);
            check.HasQueryFilter(OwnershipFilter, c => c.Collection!.OwnerId == CurrentUserId);
        });

        modelBuilder.Entity<CheckCandidate>(candidate =>
        {
            candidate.HasKey(c => new { c.CheckId, c.ItemId });
            candidate.Property(c => c.MatchMode).HasConversion<string>().HasMaxLength(16);
            candidate.HasOne(c => c.Check).WithMany(c => c.Candidates).HasForeignKey(c => c.CheckId);
            candidate.HasOne(c => c.Item).WithMany().HasForeignKey(c => c.ItemId);
            candidate.HasQueryFilter(OwnershipFilter, c => c.Check!.Collection!.OwnerId == CurrentUserId);
            candidate.HasQueryFilter(SoftDeleteFilter, c => c.Item!.DeletedAt == null);
        });
    }
}
