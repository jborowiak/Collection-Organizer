namespace SugarBags.Domain;

/// <summary>
/// Someone items came from: the choices of an item's "From" field (FR-08). Each user has their own.
/// </summary>
public sealed class Person
{
    public const int NameMaxLength = 200;

    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>The user whose list this person is in.</summary>
    public Guid OwnerId { get; set; }

    public User? Owner { get; set; }

    /// <summary>Unique in the owner's list, ignoring upper and lower case.</summary>
    public required string Name { get; set; }
}
