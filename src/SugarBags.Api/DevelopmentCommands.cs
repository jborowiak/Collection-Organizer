using System.Globalization;
using SugarBags.Application.Catalog;
using SugarBags.Application.Indexing;
using SugarBags.Infrastructure.Catalog;

namespace SugarBags.Api;

/// <summary>"dotnet run --project src/SugarBags.Api -- &lt;command&gt;": do one job and stop.</summary>
public static class DevelopmentCommands
{
    private const string Usage = """
        Commands:
          seed [count] [--photos]   Add synthetic items, with random search data if asked (development only)
          import <folder>           Add every photo of a folder as an item (development only);
                                    "dotnet run" starts in the API's folder: ../../testdata/gallery
          reindex                   Queue all photos for indexing again
        """;

    private static readonly string[] Names = ["seed", "import", "reindex"];

    public static bool IsCommand(string[] args) => args.Length > 0 && Names.Contains(args[0]);

    /// <returns>The exit code, or null when the arguments are not a command.</returns>
    public static async Task<int?> RunAsync(string[] args, WebApplication app)
    {
        if (!IsCommand(args))
        {
            return null;
        }

        var development = app.Environment.IsDevelopment();
        switch (args)
        {
            case ["seed", .. var rest] when development:
                var photos = rest.Contains("--photos");
                var numbers = rest.Where(a => a != "--photos").ToArray();
                var count = 10_000;
                if (numbers.Length > 1 || (numbers.Length == 1
                    && (!int.TryParse(numbers[0], NumberStyles.None, CultureInfo.InvariantCulture, out count) || count < 1)))
                {
                    break;
                }

                await SyntheticItems.AddAsync(app.Services, count, photos);
                Console.WriteLine($"Added {count} synthetic items, tagged \"{SyntheticItems.Tag}\".");
                return 0;

            case ["import", var folder] when development:
                if (!Directory.Exists(folder))
                {
                    Console.Error.WriteLine($"There is no folder {Path.GetFullPath(folder)}");
                    break;
                }

                return await ImportAsync(app.Services, folder);

            case ["reindex"]:
                await using (var scope = app.Services.CreateAsyncScope())
                {
                    var queued = await Reindexing.QueueAllAsync(
                        scope.ServiceProvider.GetRequiredService<IPhotoIndexStore>(),
                        scope.ServiceProvider.GetRequiredService<IIndexQueue>());
                    Console.WriteLine($"Queued {queued} photos for indexing.");
                }

                return 0;
        }

        Console.Error.WriteLine(Usage);
        return 1;
    }

    /// <summary>
    /// Adds each photo as an item named after the file, e.g. "Imported 001", unless an item of
    /// that name exists. The running API indexes them.
    /// </summary>
    private static async Task<int> ImportAsync(IServiceProvider services, string folder)
    {
        var added = 0;
        var skipped = 0;
        foreach (var path in Directory.EnumerateFiles(folder).Order(StringComparer.OrdinalIgnoreCase))
        {
            await using var scope = services.CreateAsyncScope();
            var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
            var name = $"Imported {Path.GetFileNameWithoutExtension(path)}";
            var errors = CatalogValidation.CheckPhoto(await File.ReadAllBytesAsync(path), null, null, out var photo);
            var existing = await catalog.ListAsync(new ItemQuery(name, PageSize: ItemQuery.MaxPageSize));
            if (errors.Count > 0 || existing.Items.Any(i => i.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                skipped++;
                continue;
            }

            await catalog.CreateAsync(new ItemInput(name), photo, null);
            added++;
        }

        Console.WriteLine($"Imported {added} photos, skipped {skipped}. The running API indexes them.");
        return 0;
    }
}
