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

    public static Dictionary<string, UserMessage[]> Check(ItemInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new Dictionary<string, UserMessage[]>();

        // The name is optional: a bag with a photo needs none. An empty name is stored as "".
        void Length(string field, string? value, int max)
        {
            if (value?.Trim().Length > max)
            {
                errors[field] = [UserMessage.TooLong(max)];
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
                errors[field] = [UserMessage.CharacterNotAllowed];
            }
        }

        if (input.CountryCode is not null && !CountryList.IsValid(input.CountryCode))
        {
            errors["countryCode"] = [UserMessage.UnknownCountry];
        }

        // One year of tolerance for time zones around New Year.
        var latest = DateTime.UtcNow.Year + 1;
        if (input.YearAcquired is { } year && (year < EarliestYear || year > latest))
        {
            errors["yearAcquired"] = [UserMessage.YearOutOfRange(EarliestYear, latest)];
        }

        return errors;
    }

    /// <summary>A person's new name.</summary>
    public static Dictionary<string, UserMessage[]> CheckPersonName(string? name)
    {
        var errors = new Dictionary<string, UserMessage[]>();
        if (string.IsNullOrWhiteSpace(name))
        {
            errors["name"] = [UserMessage.NameRequired];
        }
        else if (name.Trim().Length > Person.NameMaxLength)
        {
            errors["name"] = [UserMessage.TooLong(Person.NameMaxLength)];
        }
        else if (name.Contains('\0'))
        {
            errors["name"] = [UserMessage.CharacterNotAllowed];
        }

        return errors;
    }

    /// <summary>Reads the optional fields sent with a photo.</summary>
    /// <param name="side">"Front", "Back", "Other" or nothing.</param>
    /// <param name="corners">Eight comma-separated shares (0..1), or nothing.</param>
    public static Dictionary<string, UserMessage[]> CheckPhoto(
        byte[] content, string? side, string? corners, out NewPhoto? photo)
    {
        ArgumentNullException.ThrowIfNull(content);
        var errors = new Dictionary<string, UserMessage[]>();
        photo = null;

        var format = content.Length <= PhotoFile.MaxBytes ? PhotoFile.Check(content) : null;
        if (content.Length > PhotoFile.MaxBytes)
        {
            errors["photo"] = [UserMessage.PhotoTooLarge(PhotoFile.MaxBytes / (1024 * 1024))];
        }
        else if (format is null)
        {
            errors["photo"] = [UserMessage.PhotoType];
        }

        PhotoSide? parsedSide = null;
        if (!string.IsNullOrWhiteSpace(side))
        {
            // Matched by name, so that numbers are not accepted.
            var name = Enum.GetNames<PhotoSide>()
                .FirstOrDefault(n => n.Equals(side.Trim(), StringComparison.OrdinalIgnoreCase));
            if (name is null)
            {
                errors["side"] = [UserMessage.OneOf("sideInvalid", Enum.GetNames<PhotoSide>())];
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
                errors["corners"] = [UserMessage.CornersInvalid];
            }
        }

        if (errors.Count == 0)
        {
            photo = new NewPhoto(content, format!, parsedSide, parsedCorners);
        }

        return errors;
    }
}
