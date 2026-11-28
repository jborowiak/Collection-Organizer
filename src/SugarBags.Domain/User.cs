namespace SugarBags.Domain;

public sealed class User
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>The identity provider's stable id of the user (never the e-mail address).</summary>
    public required string ExternalId { get; set; }

    public string? DisplayName { get; set; }

    public List<Collection> Collections { get; } = [];
}
