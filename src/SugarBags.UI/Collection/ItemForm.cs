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

    [StringLength(Short, ErrorMessage = "At most {1} characters.")]
    public string? Brand { get; set; }

    [StringLength(Short, ErrorMessage = "At most {1} characters.")]
    public string? Country { get; set; }

    [StringLength(Short, ErrorMessage = "At most {1} characters.")]
    public string? City { get; set; }

    // The API checks the upper end against the current year.
    [Range(1800, 9999, ErrorMessage = "A year from {1}.")]
    public int? YearAcquired { get; set; }

    [StringLength(Short, ErrorMessage = "At most {1} characters.")]
    public string? Source { get; set; }

    [StringLength(Long, ErrorMessage = "At most {1} characters.")]
    public string? Tags { get; set; }

    [StringLength(Long, ErrorMessage = "At most {1} characters.")]
    public string? Notes { get; set; }

    public static ItemForm From(ItemDetails item) => new()
    {
        Name = item.Name,
        Description = item.Description,
        Brand = item.Brand,
        Country = item.Country,
        City = item.City,
        YearAcquired = item.YearAcquired,
        Source = item.Source,
        Tags = item.Tags,
        Notes = item.Notes,
    };

    public ItemInput ToInput() => new(
        Name?.Trim() ?? "", Clean(Description), Clean(Brand), Clean(Country), Clean(City),
        YearAcquired, Clean(Source), Clean(Tags), Clean(Notes));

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
