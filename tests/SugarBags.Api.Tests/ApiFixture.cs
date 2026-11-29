using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SugarBags.Application.Catalog;
using SugarBags.Domain;
using SugarBags.Infrastructure.Persistence;
using Testcontainers.Azurite;
using Testcontainers.PostgreSql;

namespace SugarBags.Api.Tests;

/// <summary>
/// The real API on a fresh database and storage emulator in Docker. Each test user signs in with
/// its own token (<see cref="TestTokens"/>); every account is allowed unless a fixture says otherwise.
/// </summary>
public class ApiFixture : IAsyncLifetime
{
    // Keep in step with docker-compose.yml.
    private const string PostgresImage = "pgvector/pgvector:0.8.7-pg18";
    private const string AzuriteImage = "mcr.microsoft.com/azure-storage/azurite:3.38.0";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImage).Build();

    private readonly AzuriteContainer _azurite = new AzuriteBuilder(AzuriteImage)
        .WithCommand("--skipApiVersionCheck")
        .Build();

    private WebApplicationFactory<Program>? _factory;

    public WebApplicationFactory<Program> Factory => _factory!;

    /// <summary>Extra configuration. Indexing is off, so that photos stay as uploaded.</summary>
    protected virtual IReadOnlyDictionary<string, string> Settings { get; } =
        new Dictionary<string, string> { ["Indexing:Enabled"] = "false" };

    /// <summary>False to test the configured list of allowed accounts.</summary>
    protected virtual bool AllowsEveryAccount => true;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _azurite.StartAsync());
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Database", _postgres.GetConnectionString());
            builder.UseSetting("ConnectionStrings:Storage", _azurite.GetConnectionString());
            foreach (var (key, value) in TestTokens.Settings.Concat(Settings))
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services =>
            {
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, TestTokens.Trust);
                if (AllowsEveryAccount)
                {
                    services.RemoveAll<IAllowedAccounts>();
                    services.AddSingleton<IAllowedAccounts, EveryAccount>();
                }
            });
        });
        _ = _factory.Server; // Starts the app, which applies the migrations.
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        await _postgres.DisposeAsync();
        await _azurite.DisposeAsync();
    }

    /// <summary>A new user with an empty collection, and a client that acts as that user.</summary>
    public async Task<TestUser> CreateUserAsync()
    {
        var user = new User { ExternalId = Guid.NewGuid().ToString() };
        user.Collections.Add(new Collection { Name = "Sugar bags" });
        await WithDatabaseAsync(async context =>
        {
            context.Users.Add(user);
            await context.SaveChangesAsync();
        });

        return new TestUser(user.Id, ClientFor(TestTokens.Create(user.ExternalId)));
    }

    /// <summary>A client that sends this access token.</summary>
    public HttpClient ClientFor(string token)
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Direct access to the database, past the API.</summary>
    public async Task WithDatabaseAsync(Func<SugarBagsDbContext, Task> action)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<SugarBagsDbContext>());
    }

    private sealed class EveryAccount : IAllowedAccounts
    {
        public bool Contains(string accountId) => true;
    }
}

public sealed record TestUser(Guid Id, HttpClient Client)
{
    /// <summary>Bytes that start like a JPEG, which is all the upload checks.</summary>
    public static byte[] Jpeg(byte marker = 1) => [0xFF, 0xD8, 0xFF, 0xE0, marker, 2, 3, 4];

    public static MultipartFormDataContent Form(
        string? name = null, byte[]? photo = null, params (string Field, string Value)[] fields)
    {
        var form = new MultipartFormDataContent();
        if (name is not null)
        {
            form.Add(new StringContent(name), "name");
        }

        foreach (var (field, value) in fields)
        {
            form.Add(new StringContent(value), field);
        }

        if (photo is not null)
        {
            var content = new ByteArrayContent(photo);
            content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            form.Add(content, "photo", "photo.jpg");
        }

        return form;
    }

    public async Task<ItemDetails> CreateItemAsync(string name, byte[]? photo = null)
    {
        using var response = await Client.PostAsync("/api/items", Form(name, photo));
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ItemDetails>(ApiFixture.Json))!;
    }

    public async Task<T> GetAsync<T>(string url) => (await Client.GetFromJsonAsync<T>(url, ApiFixture.Json))!;

    public async Task<string[]> NamesAsync(string query = "") =>
        (await GetAsync<ItemPage>("/api/items" + query)).Items.Select(i => i.Name).ToArray();
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "Api";
}
