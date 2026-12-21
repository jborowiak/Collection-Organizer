namespace SugarBags.Application;

/// <summary>
/// A message for the user: English text, and a stable code with values from which the client
/// writes it in the user's language (architecture §4.1 "Languages", §7). The client shows the text
/// when it does not know the code.
/// </summary>
/// <param name="Code">Stable; the client's translation key is <c>errors.</c> + the code.</param>
/// <param name="Text">The message in English.</param>
/// <param name="Values">Numbers or names in the message, named as the client's translations use them.</param>
public sealed record UserMessage(string Code, string Text, IReadOnlyDictionary<string, object>? Values = null)
{
    public static UserMessage TooLong(int max) =>
        new("tooLong", $"At most {max} characters.", new Dictionary<string, object> { ["max"] = max });

    public static UserMessage CharacterNotAllowed { get; } =
        new("characterNotAllowed", "Contains a character that is not allowed.");

    public static UserMessage UnknownCountry { get; } = new("unknownCountry", "Choose a country from the list.");

    public static UserMessage YearOutOfRange(int min, int max) =>
        new("yearOutOfRange", $"A year from {min} to {max}.", new Dictionary<string, object> { ["min"] = min, ["max"] = max });

    public static UserMessage NameRequired { get; } = new("nameRequired", "A name is required.");

    public static UserMessage PhotoTooLarge(int megabytes) =>
        new("photoTooLarge", $"The photo is larger than {megabytes} MB.", new Dictionary<string, object> { ["mb"] = megabytes });

    public static UserMessage PhotoType { get; } = new("photoType", "The photo must be a JPEG, PNG or WebP image.");

    public static UserMessage PhotoRequired { get; } = new("photoRequired", "A photo is required.");

    public static UserMessage PhotoUnreadable { get; } = new("photoUnreadable", "The photo could not be read.");

    public static UserMessage PhotoOrCornersUnusable { get; } =
        new("photoOrCornersUnusable", "The photo or its corners could not be used.");

    public static UserMessage OneOf(string code, IEnumerable<string> choices) =>
        new(code, $"One of {string.Join(", ", choices)}.");

    public static UserMessage CornersInvalid { get; } =
        new("cornersInvalid", "Eight numbers from 0 to 1, separated by commas: x and y of four points.");

    public static UserMessage PhotoOrCheck { get; } = new("photoOrCheck", "Send a photo or a check, not both.");

    public static UserMessage PhotoOrName { get; } = new("photoOrName", "Send a photo, a name or both.");

    public static UserMessage NoSuchItem { get; } = new("noSuchItem", "There is no such item.");

    public static UserMessage NoSuchCheck { get; } = new("noSuchCheck", "There is no such check.");

    public static UserMessage CheckAlreadyUsed { get; } = new("checkAlreadyUsed", "An item was already created from this check.");

    public static UserMessage CheckPhotoGone { get; } =
        new("checkPhotoGone", "The photo of this check is no longer stored; send it again.");

    public static UserMessage PageInvalid { get; } = new("pageInvalid", "At least 1.");

    public static UserMessage PageSizeInvalid(int max) =>
        new("pageSizeInvalid", $"From 1 to {max}.", new Dictionary<string, object> { ["max"] = max });

    public static UserMessage CountryFilterInvalid(string none) =>
        new("countryFilterInvalid", $"A country code or {none}.", new Dictionary<string, object> { ["none"] = none });

    public static UserMessage PersonNameTaken { get; } = new("personNameTaken", "Another person already has this name.");

    public static UserMessage PersonInUse { get; } =
        new("personInUse", "This person cannot be removed while items are connected to them.");
}
