using System.Text.Encodings.Web;
using System.Text.Json;
using SugarBags.Countries;

namespace SugarBags.Application.Tests;

/// <summary>
/// The web client's copy of the country list (src/client/src/app/countries/countries.json) must
/// match <see cref="CountryList"/>, so that its dropdowns offer exactly what the API accepts.
/// Run with the environment variable UPDATE_CLIENT_COUNTRIES=1 to write the file again.
/// </summary>
public class ClientCountriesTests
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        // Names such as "Åland Islands" stay readable in the file.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    [Fact]
    public void ClientCountryListIsUpToDate()
    {
        var path = Path.Combine(RepositoryRoot(), "src", "client", "src", "app", "countries", "countries.json");
        var expected = JsonSerializer.Serialize(
            CountryList.All().Select(c => new { code = c.Code, name = c.Name }), Json).ReplaceLineEndings("\n") + "\n";

        if (Environment.GetEnvironmentVariable("UPDATE_CLIENT_COUNTRIES") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, expected);
        }

        Assert.True(File.Exists(path), $"{path} is missing; run the tests with UPDATE_CLIENT_COUNTRIES=1.");
        var actual = File.ReadAllText(path).ReplaceLineEndings("\n");
        Assert.True(
            expected == actual,
            $"{path} differs from CountryList; run the tests with UPDATE_CLIENT_COUNTRIES=1 to write it again.");
    }

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "SugarBags.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException("The repository root (SugarBags.slnx) was not found.");
    }
}
