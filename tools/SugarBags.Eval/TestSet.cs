namespace SugarBags.Eval;

/// <param name="Id">File name without extension; equal ids in gallery and queries are the same bag.</param>
internal sealed record Photo(string Id, string Path);

/// <summary>The folder structure from step 3 of the MVP plan.</summary>
internal sealed record TestSet(
    IReadOnlyList<Photo> Gallery,
    IReadOnlyList<Photo> Queries,
    IReadOnlyList<Photo> Distractors,
    IReadOnlyList<(string First, string Second)> TrickyPairs)
{
    private static readonly string[] Extensions = [".jpg", ".jpeg", ".png"];

    public static TestSet Load(string folder)
    {
        var gallery = Photos(folder, "gallery", required: true);
        var queries = Photos(folder, "queries", required: true);
        var distractors = Photos(folder, "distractors", required: false);

        var known = gallery.Select(p => p.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (known.Count != gallery.Count)
        {
            throw new InvalidDataException("Two gallery photos have the same name.");
        }

        var orphans = queries.Where(q => !known.Contains(q.Id)).Select(q => q.Id).ToList();
        if (orphans.Count > 0)
        {
            throw new InvalidDataException($"Queries without a gallery photo: {string.Join(", ", orphans)}");
        }

        return new TestSet(gallery, queries, distractors, Pairs(Path.Combine(folder, "tricky.csv"), known));
    }

    private static List<Photo> Photos(string folder, string name, bool required)
    {
        var path = Path.Combine(folder, name);
        var photos = Directory.Exists(path)
            ? Directory.EnumerateFiles(path)
                .Where(f => Extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .Order(StringComparer.OrdinalIgnoreCase)
                .Select(f => new Photo(Path.GetFileNameWithoutExtension(f), f))
                .ToList()
            : [];

        return required && photos.Count == 0
            ? throw new InvalidDataException($"No photos found in {path}")
            : photos;
    }

    private static List<(string, string)> Pairs(string path, HashSet<string> known)
    {
        var pairs = new List<(string, string)>();
        if (!File.Exists(path))
        {
            return pairs;
        }

        foreach (var line in File.ReadLines(path).Where(l => !string.IsNullOrWhiteSpace(l)))
        {
            var ids = line.Split(',', StringSplitOptions.TrimEntries);
            if (ids.Length != 2 || !known.Contains(ids[0]) || !known.Contains(ids[1]))
            {
                throw new InvalidDataException($"tricky.csv: '{line}' is not a pair of gallery numbers.");
            }

            pairs.Add((ids[0], ids[1]));
        }

        return pairs;
    }
}
