namespace SugarBags.Domain;

/// <summary>Someone items came from: the choices of an item's "From" field (FR-08).</summary>
public sealed class Person
{
    public const int NameMaxLength = 200;

    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>Unique, ignoring upper and lower case.</summary>
    public required string Name { get; set; }
}
