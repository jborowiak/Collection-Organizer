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

    /// <summary>ISO 3166-1 alpha-2 code, upper case; null when not set.</summary>
    public string? CountryCode { get; set; }

    public const int CountryCodeLength = 2;

    public string? City { get; set; }

    public int? YearAcquired { get; set; }

    public string? Tags { get; set; }

    /// <summary>The person the item came from (FR-08).</summary>
    public Guid? FromPersonId { get; set; }

    public Person? From { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<ItemPhoto> Photos { get; } = [];
}
