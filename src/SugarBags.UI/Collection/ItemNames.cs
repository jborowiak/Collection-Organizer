namespace SugarBags.UI.Collection;

/// <summary>How an item's name is shown; the name is optional, so it may be empty.</summary>
public static class ItemNames
{
    public const string Unnamed = "Unnamed bag";

    public static string Show(string? name) => string.IsNullOrWhiteSpace(name) ? Unnamed : name;
}
