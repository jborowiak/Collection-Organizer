namespace SugarBags.Domain;

public sealed class Collection
{
    public const string SugarBagType = "SugarBag";

    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid OwnerId { get; set; }

    public User? Owner { get; set; }

    public required string Name { get; set; }

    public string ItemType { get; set; } = SugarBagType;

    public List<Item> Items { get; } = [];
}
