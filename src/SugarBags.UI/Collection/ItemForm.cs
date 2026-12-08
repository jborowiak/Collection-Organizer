using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components.Forms;
using SugarBags.UI.Api;

namespace SugarBags.UI.Collection;

/// <summary>The edit form's fields. The limits repeat the API's, so most mistakes show before saving.</summary>
public sealed class ItemForm
{
    private const int Short = 200;
    private const int Long = 4000;

    [Required(ErrorMessage = "A name is required.")]
    [StringLength(Short, ErrorMessage = "At most {1} characters.")]
    public string? Name { get; set; }

    [StringLength(Long, ErrorMessage = "At most {1} characters.")]
    public string? Description { get; set; }

    /// <summary>A code from the country list; null or empty for no country.</summary>
    public string? CountryCode { get; set; }

    [StringLength(Short, ErrorMessage = "At most {1} characters.")]
    public string? City { get; set; }

    // The API checks the upper end against the current year.
    [Range(1800, 9999, ErrorMessage = "A year from {1}.")]
    public int? YearAcquired { get; set; }

    [StringLength(Long, ErrorMessage = "At most {1} characters.")]
    public string? Tags { get; set; }

    [StringLength(Short, ErrorMessage = "At most {1} characters.")]
    public string? From { get; set; }

    public static ItemForm Of(ItemDetails item) => new()
    {
        Name = item.Name,
        Description = item.Description,
        CountryCode = item.CountryCode,
        City = item.City,
        YearAcquired = item.YearAcquired,
        Tags = item.Tags,
        From = item.From,
    };

    public ItemInput ToInput() => new(
        Name?.Trim() ?? "", Clean(Description), Clean(CountryCode), Clean(City),
        YearAcquired, Clean(Tags), Clean(From));

    /// <summary>Shows the API's field errors next to the fields they belong to.</summary>
    public void ShowServerErrors(EditContext context, ValidationMessageStore store, ApiException error)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(error);
        foreach (var (field, messages) in error.Errors)
        {
            var property = typeof(ItemForm).GetProperties()
                .FirstOrDefault(p => p.Name.Equals(field, StringComparison.OrdinalIgnoreCase));
            if (property is not null)
            {
                store.Add(new FieldIdentifier(this, property.Name), messages);
            }
        }

        context.NotifyValidationStateChanged();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
