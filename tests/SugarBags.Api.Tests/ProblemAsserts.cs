using System.Text.Json;

namespace SugarBags.Api.Tests;

/// <summary>Error answers carry codes for the client's translations (architecture §7).</summary>
public static class ProblemAsserts
{
    /// <summary>Every message of the field has a code, in the same order as the texts.</summary>
    public static void FieldHasCodes(string body, string field)
    {
        using var json = JsonDocument.Parse(body);
        var texts = json.RootElement.GetProperty("errors").GetProperty(field).EnumerateArray().ToList();
        var codes = json.RootElement.GetProperty("codes").GetProperty(field).EnumerateArray().ToList();
        Assert.Equal(texts.Count, codes.Count);
        Assert.All(codes, c => Assert.False(string.IsNullOrWhiteSpace(c.GetProperty("code").GetString())));
    }

    /// <summary>The detail of a problem that is not about fields has this code.</summary>
    public static async Task HasCodeAsync(HttpResponseMessage response, string code)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("detail").GetString()));
    }
}
