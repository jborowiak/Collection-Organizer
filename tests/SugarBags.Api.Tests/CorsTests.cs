namespace SugarBags.Api.Tests;

/// <summary>The web app runs on another origin and may call the API; other websites may not.</summary>
public sealed class CorsTests(CorsTests.Fixture fixture) : IClassFixture<CorsTests.Fixture>
{
    private const string WebApp = "https://localhost:7100";

    [Fact]
    public async Task Preflight_from_the_web_app_is_allowed()
    {
        using var response = await PreflightAsync(WebApp);

        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal(WebApp, Header(response, "Access-Control-Allow-Origin"));
        Assert.Contains("POST", Header(response, "Access-Control-Allow-Methods"));
    }

    [Fact]
    public async Task Preflight_from_another_website_gets_no_permission()
    {
        using var response = await PreflightAsync("https://example.com");

        Assert.Null(Header(response, "Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Answers_to_the_web_app_carry_its_origin()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("Origin", WebApp);

        using var response = await fixture.Factory.CreateClient().SendAsync(request);

        Assert.Equal(WebApp, Header(response, "Access-Control-Allow-Origin"));
    }

    private async Task<HttpResponseMessage> PreflightAsync(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/duplicate-checks");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type");
        return await fixture.Factory.CreateClient().SendAsync(request);
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : null;

    public sealed class Fixture : ApiFixture
    {
        protected override IReadOnlyDictionary<string, string> Settings { get; } = new Dictionary<string, string>
        {
            ["Indexing:Enabled"] = "false",
            ["Cors:AllowedOrigins:0"] = WebApp + "/",
        };
    }
}
