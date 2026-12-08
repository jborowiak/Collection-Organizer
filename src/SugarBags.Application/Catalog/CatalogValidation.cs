using System.Globalization;
using SugarBags.Countries;
using SugarBags.Domain;

namespace SugarBags.Application.Catalog;

/// <summary>Checks user input. Errors are listed per field, named as in the API.</summary>
public static class CatalogValidation
{
    public const int ShortTextMaxLength = 200;
    public const int LongTextMaxLength = 4000;
    public const int EarliestYear = 1800;

    public static Dictionary<string, string[]> Check(ItemInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(input.Name))
        {
            errors["name"] = ["A name is required."];
        }

        void Length(string field, string? value, int max)
        {
            if (value?.Trim().Length > max)
            {
                errors[field] = [$"At most {max} characters."];
            }
        }

        Length("name", input.Name, Item.NameMaxLength);
        Length("description", input.Description, LongTextMaxLength);
        Length("city", input.City, ShortTextMaxLength);
        Length("tags", input.Tags, LongTextMaxLength);
        Length("from", input.From, Person.NameMaxLength);

        // The database cannot store the character with code 0.
        foreach (var (field, value) in new[]
        {
            ("name", input.Name), ("description", input.Description),
            ("city", input.City), ("tags", input.Tags), ("from", input.From),
        })
        {
            if (value?.Contains('\0') == true)
            {
                errors[field] = ["Contains a character that is not allowed."];
            }
        }

        if (input.CountryCode is not null && !CountryList.IsValid(input.CountryCode))
        {
            errors["countryCode"] = ["Choose a country from the list."];
        }

        // One year of tolerance for time zones around New Year.
        var latest = DateTime.UtcNow.Year + 1;
        if (input.YearAcquired is { } year && (year < EarliestYear || year > latest))
        {
            errors["yearAcquired"] = [$"A year from {EarliestYear} to {latest}."];
        }

        return errors;
    }

    /// <summary>A person's new name.</summary>
    public static Dictionary<string, string[]> CheckPersonName(string? name)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(name))
        {
            errors["name"] = ["A name is required."];
        }
        else if (name.Trim().Length > Person.NameMaxLength)
        {
            errors["name"] = [$"At most {Person.NameMaxLength} characters."];
        }
        else if (name.Contains('\0'))
        {
            errors["name"] = ["Contains a character that is not allowed."];
        }

        return errors;
    }

    /// <summary>Reads the optional fields sent with a photo.</summary>
    /// <param name="side">"Front", "Back", "Other" or nothing.</param>
    /// <param name="corners">Eight comma-separated shares (0..1), or nothing.</param>
    public static Dictionary<string, string[]> CheckPhoto(
        byte[] content, string? side, string? corners, out NewPhoto? photo)
    {
        ArgumentNullException.ThrowIfNull(content);
        var errors = new Dictionary<string, string[]>();
        photo = null;

        var format = content.Length <= PhotoFile.MaxBytes ? PhotoFile.Check(content) : null;
        if (content.Length > PhotoFile.MaxBytes)
        {
            errors["photo"] = [$"The photo is larger than {PhotoFile.MaxBytes / (1024 * 1024)} MB."];
        }
        else if (format is null)
        {
            errors["photo"] = ["The photo must be a JPEG, PNG or WebP image."];
        }

        PhotoSide? parsedSide = null;
        if (!string.IsNullOrWhiteSpace(side))
        {
            // Matched by name, so that numbers are not accepted.
            var name = Enum.GetNames<PhotoSide>()
                .FirstOrDefault(n => n.Equals(side.Trim(), StringComparison.OrdinalIgnoreCase));
            if (name is null)
            {
                errors["side"] = [$"One of {string.Join(", ", Enum.GetNames<PhotoSide>())}."];
            }
            else
            {
                parsedSide = Enum.Parse<PhotoSide>(name);
            }
        }

        double[]? parsedCorners = null;
        if (!string.IsNullOrWhiteSpace(corners))
        {
            var parts = corners.Split(',', StringSplitOptions.TrimEntries);
            var values = new double[parts.Length];
            var readable = parts.Length == 8;
            for (var i = 0; readable && i < parts.Length; i++)
            {
                readable = double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i])
                    && values[i] is >= 0 and <= 1;
            }

            if (readable)
            {
                parsedCorners = values;
            }
            else
            {
                errors["corners"] = ["Eight numbers from 0 to 1, separated by commas: x and y of four points."];
            }
        }

        if (errors.Count == 0)
        {
            photo = new NewPhoto(content, format!, parsedSide, parsedCorners);
        }

        return errors;
    }
}
