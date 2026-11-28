using System.Text.Json;
using SugarBags.Application.Vision;

namespace SugarBags.Eval;

/// <summary>
/// Corners set by hand, standing in for the user who drags them in the app. They show how well
/// matching works when the crop is right.
/// </summary>
/// <remarks>
/// The file maps "folder/id" to four [x, y] points in any order, as shares (0..1) of the width and
/// height of the upright photo: <c>{ "queries/021": [[0.1, 0.4], [0.9, 0.4], [0.9, 0.5], [0.1, 0.5]] }</c>
/// </remarks>
internal sealed class MarkedCorners
{
    private readonly Dictionary<string, double[][]> _byPhoto;

    private MarkedCorners(Dictionary<string, double[][]> byPhoto) => _byPhoto = byPhoto;

    public static MarkedCorners None { get; } = new([]);

    public int Count => _byPhoto.Count;

    public static MarkedCorners Load(string path, TestSet testSet)
    {
        Dictionary<string, double[][]>? entries;
        try
        {
            entries = JsonSerializer.Deserialize<Dictionary<string, double[][]>>(File.ReadAllText(path));
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{path}: {exception.Message}");
        }

        var known = testSet.Gallery.Concat(testSet.Queries).Concat(testSet.Distractors)
            .Select(Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, points) in entries ?? [])
        {
            if (!known.Contains(key))
            {
                throw new InvalidDataException($"{path}: there is no photo '{key}'.");
            }

            if (points is not { Length: 4 } || points.Any(p => p is not { Length: 2 } || p.Any(v => v is < 0 or > 1)))
            {
                throw new InvalidDataException($"{path}: '{key}' needs four [x, y] points between 0 and 1.");
            }
        }

        return new MarkedCorners(new Dictionary<string, double[][]>(entries ?? [], StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>The marked corners of a photo, or null when it is not marked.</summary>
    public IReadOnlyList<ImagePoint>? Find(Photo photo) =>
        _byPhoto.TryGetValue(Key(photo), out var points)
            ? points.Select(p => new ImagePoint(p[0], p[1])).ToList()
            : null;

    private static string Key(Photo photo) => $"{Path.GetFileName(Path.GetDirectoryName(photo.Path))}/{photo.Id}";
}
