using SugarBags.Countries;

namespace SugarBags.Application.Tests;

public class CountryListTests
{
    [Fact]
    public void CodesAreUniqueUpperCaseLetters()
    {
        var all = CountryList.All();

        Assert.Equal(all.Count, all.Select(c => c.Code).Distinct().Count());
        Assert.All(all, c =>
        {
            Assert.Equal(CountryList.CodeLength, c.Code.Length);
            Assert.All(c.Code, ch => Assert.InRange(ch, 'A', 'Z'));
            Assert.False(string.IsNullOrWhiteSpace(c.Name));
        });
        Assert.InRange(all.Count, 249, 250);
    }

    [Fact]
    public void NamesAreSortedIgnoringAccents()
    {
        var names = CountryList.All().Select(c => Plain(c.Name)).ToList();

        for (var i = 1; i < names.Count; i++)
        {
            Assert.True(string.CompareOrdinal(names[i - 1], names[i]) < 0, $"{names[i - 1]} before {names[i]}");
        }
    }

    [Fact]
    public void NamesAreLookedUpByExactCode()
    {
        Assert.Equal("Poland", CountryList.Name("PL"));
        Assert.Equal("Poland", CountryList.Name("PL", "xx"));
        Assert.Null(CountryList.Name("pl"));
        Assert.Null(CountryList.Name(null));
        Assert.True(CountryList.IsValid("PL"));
        Assert.False(CountryList.IsValid("pl"));
        Assert.False(CountryList.IsValid("Poland"));
        Assert.False(CountryList.IsValid(""));
    }

    // String normalization does nothing with invariant globalization (see Directory.Build.props).
    private static string Plain(string text) => text
        .Replace('Å', 'A').Replace('ô', 'o').Replace('ç', 'c').Replace('é', 'e').Replace('ü', 'u');
}
