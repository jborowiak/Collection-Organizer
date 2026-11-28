namespace SugarBags.Domain;

/// <summary>One thing in a collection. It needs a name; photos and everything else are optional.</summary>
public sealed class Item
{
    public const int NameMaxLength = 200;

    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid CollectionId { get; set; }

    public Collection? Collection { get; set; }

    public required string Name { get; set; }

    public string? Description { get; set; }

    /// <summary>Brand or venue.</summary>
    public string? Brand { get; set; }

    public string? Country { get; set; }

    public string? City { get; set; }

    public int? YearAcquired { get; set; }

    /// <summary>Where it was found.</summary>
    public string? Source { get; set; }

    public string? Tags { get; set; }

    public string? Notes { get; set; }

    /// <summary>Post-MVP (FR-27); stored from the start, not shown yet.</summary>
    public int CopiesOwned { get; set; } = 1;

    public string? OcrText { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Set instead of removing the row (soft delete).</summary>
    public DateTimeOffset? DeletedAt { get; set; }

    public List<ItemPhoto> Photos { get; } = [];
}
