using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using SugarBags.Application.Catalog;
using SugarBags.Application.DuplicateDetection;
using SugarBags.Domain;
using SugarBags.Infrastructure.Identity;

namespace SugarBags.Api.Tests;

/// <summary>Who gets in, and that users see only their own data (FR-50, FR-51).</summary>
public sealed class AuthenticationTests(AuthenticationTests.Fixture fixture)
    : IClassFixture<AuthenticationTests.Fixture>
{
    private const string Owner = "aaaaaaaa-0000-0000-0000-000000000001";
    private const string Newcomer = "aaaaaaaa-0000-0000-0000-000000000002";
    private const string Neighbour = "aaaaaaaa-0000-0000-0000-000000000003";
    private const string Stranger = "bbbbbbbb-0000-0000-0000-000000000009";

    [Fact]
    public async Task Every_api_endpoint_refuses_a_request_without_a_token()
    {
        var client = fixture.Factory.CreateClient();
        var endpoints = fixture.Factory.Services.GetServices<EndpointDataSource>()
            .SelectMany(s => s.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.TrimStart('/').StartsWith("api/", StringComparison.Ordinal))
            .ToList();

        Assert.True(endpoints.Count >= 12, $"Only {endpoints.Count} endpoints found.");
        foreach (var endpoint in endpoints)
        {
            var path = "/" + endpoint.RoutePattern.RawText!.TrimStart('/')
                .Replace("{id:guid}", Guid.NewGuid().ToString());
            var method = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Single();

            using var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

            Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{method} {path}: {response.StatusCode}");
        }
    }

    [Fact]
    public async Task Health_needs_no_token()
    {
        using var response = await fixture.Factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("signature")]
    [InlineData("audience")]
    [InlineData("issuer")]
    [InlineData("expired")]
    [InlineData("text")]
    public async Task A_token_that_is_not_for_this_api_is_refused(string flaw)
    {
        var token = flaw switch
        {
            "signature" => TestTokens.Create(Owner, key: new RsaSecurityKey(RSA.Create(2048)) { KeyId = "test-key" }),
            "audience" => TestTokens.Create(Owner, audience: "33333333-3333-3333-3333-333333333333"),
            "issuer" => TestTokens.Create(Owner, issuer: "https://login.example.com/v2.0"),
            "expired" => TestTokens.Create(Owner, lifetime: TimeSpan.FromHours(-1)),
            _ => "not-a-token",
        };

        using var response = await fixture.ClientFor(token).GetAsync("/api/stats");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("something_else")]
    public async Task A_token_without_the_permission_is_refused(string? scope)
    {
        using var response = await fixture.ClientFor(TestTokens.Create(Owner, scope)).GetAsync("/api/stats");

        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden });
    }

    [Fact]
    public async Task An_account_that_is_not_listed_is_refused_told_its_id_and_not_created()
    {
        var client = fixture.ClientFor(TestTokens.Create(Stranger));

        using var response = await client.GetAsync("/api/items");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(Stranger, problem.GetProperty("accountId").GetString());
        await fixture.WithDatabaseAsync(async context =>
            Assert.False(await context.Users.AnyAsync(u => u.ExternalId == Stranger)));
    }

    [Fact]
    public async Task The_first_sign_in_creates_one_user_with_one_collection_even_with_requests_at_once()
    {
        var client = fixture.ClientFor(TestTokens.Create(Newcomer, name: "New Collector"));

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => client.GetAsync("/api/stats")));
        var again = await client.GetAsync("/api/stats");

        Assert.All(responses.Append(again), r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        await fixture.WithDatabaseAsync(async context =>
        {
            var user = await context.Users.SingleAsync(u => u.ExternalId == Newcomer);
            Assert.Equal("New Collector", user.DisplayName);
            var collection = await context.Collections
                .IgnoreQueryFilters()
                .SingleAsync(c => c.OwnerId == user.Id);
            Assert.Equal(UserAccounts.DefaultCollectionName, collection.Name);
            Assert.Equal(Collection.SugarBagType, collection.ItemType);
        });
    }

    [Fact]
    public async Task Users_cannot_read_change_or_check_against_each_others_items()
    {
        var alice = new TestUser(Guid.Empty, fixture.ClientFor(TestTokens.Create(Owner)));
        var bob = new TestUser(Guid.Empty, fixture.ClientFor(TestTokens.Create(Neighbour)));
        var item = await alice.CreateItemAsync("Alice's bag", TestUser.Jpeg());
        var photo = item.Photos.Single().Id;
        using var aliceCheck = await alice.Client.PostAsync("/api/duplicate-checks", TestUser.Form("Alice's bag"));
        var check = (await aliceCheck.Content.ReadFromJsonAsync<CheckResult>(ApiFixture.Json))!;

        Assert.Empty(await bob.NamesAsync());
        Assert.Equal(0, (await bob.GetAsync<CollectionStats>("/api/stats")).ItemCount);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.Client.GetAsync($"/api/items/{item.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await bob.Client.PutAsJsonAsync($"/api/items/{item.Id}", new ItemInput("Taken"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.Client.DeleteAsync($"/api/items/{item.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.Client.PostAsync(
            $"/api/items/{item.Id}/photos", TestUser.Form(photo: TestUser.Jpeg()))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.Client.DeleteAsync($"/api/photos/{photo}")).StatusCode);

        using var bobCheck = await bob.Client.PostAsync("/api/duplicate-checks", TestUser.Form("Alice's bag"));
        var found = (await bobCheck.Content.ReadFromJsonAsync<CheckResult>(ApiFixture.Json))!;
        Assert.Empty(found.Candidates);

        Assert.Equal(HttpStatusCode.NotFound, (await bob.Client.PostAsJsonAsync(
            $"/api/duplicate-checks/{check.CheckId}/decision", new { decision = "New" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await bob.Client.PostAsJsonAsync(
            $"/api/duplicate-checks/{found.CheckId}/decision",
            new { decision = "Duplicate", itemId = item.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await bob.Client.PostAsync(
            "/api/items", TestUser.Form("From her check", null, ("checkId", check.CheckId.ToString())))).StatusCode);

        Assert.Equal(new[] { "Alice's bag" }, await alice.NamesAsync());
        Assert.Single((await alice.GetAsync<ItemDetails>($"/api/items/{item.Id}")).Photos);
    }

    [Fact]
    public void The_development_user_is_refused_outside_development()
    {
        using var factory = fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Production);
            builder.UseSetting(Authentication.DevelopmentUserKey, "true");
        });

        var error = Assert.ThrowsAny<Exception>(() => factory.Server);

        Assert.Contains("only allowed in development", error.ToString());
    }

    /// <summary>The real list of allowed accounts, with three ids on it.</summary>
    public sealed class Fixture : ApiFixture
    {
        protected override bool AllowsEveryAccount => false;

        protected override IReadOnlyDictionary<string, string> Settings { get; } = new Dictionary<string, string>
        {
            ["Indexing:Enabled"] = "false",
            ["Auth:AllowedAccountIds:0"] = Owner,
            ["Auth:AllowedAccountIds:1"] = Newcomer,
            ["Auth:AllowedAccountIds:2"] = Neighbour,
        };
    }
}
