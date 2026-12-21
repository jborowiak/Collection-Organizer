using System.Net;
using System.Net.Http.Json;
using Azure.Storage.Queues;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SugarBags.Application.Catalog;
using SugarBags.Domain;
using SugarBags.Infrastructure.Storage;

namespace SugarBags.Api.Tests;

[Collection(ApiCollection.Name)]
public class CatalogTests(ApiFixture fixture)
{
    private static readonly HttpClient Storage = new();

    [Fact]
    public async Task ItemCanBeCreatedReadChangedAndDeleted()
    {
        var user = await fixture.CreateUserAsync();

        using var created = await user.Client.PostAsync("/api/items", TestUser.Form(
            "  Café Central  ", null, ("description", "Blue stripes"), ("yearAcquired", "2024"), ("countryCode", "AT")));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var item = (await created.Content.ReadFromJsonAsync<ItemDetails>(ApiFixture.Json))!;
        Assert.Equal($"/api/items/{item.Id}", created.Headers.Location!.AbsolutePath);
        Assert.Equal(("Café Central", "Blue stripes", 2024, "AT"),
            (item.Name, item.Description, item.YearAcquired, item.CountryCode));
        Assert.Empty(item.Photos);
        Assert.Equal("Café Central", (await user.GetAsync<ItemDetails>($"/api/items/{item.Id}")).Name);

        // An update replaces everything the user can enter.
        using var updated = await user.Client.PutAsJsonAsync(
            $"/api/items/{item.Id}", new ItemInput("Café Zentral", Tags: "Moved", Description: " "));

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var changed = await user.GetAsync<ItemDetails>($"/api/items/{item.Id}");
        Assert.Equal(("Café Zentral", "Moved"), (changed.Name, changed.Tags));
        Assert.Null(changed.Description);
        Assert.Null(changed.YearAcquired);

        Assert.Equal(HttpStatusCode.NoContent, (await user.Client.DeleteAsync($"/api/items/{item.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await user.Client.GetAsync($"/api/items/{item.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await user.Client.DeleteAsync($"/api/items/{item.Id}")).StatusCode);
        Assert.Empty(await user.NamesAsync());
        await fixture.WithDatabaseAsync(async context =>
            Assert.False(await context.Items.IgnoreQueryFilters().AnyAsync(i => i.Id == item.Id)));
    }

    [Fact]
    public async Task DeletingAnItemRemovesItsPhotoFiles()
    {
        var user = await fixture.CreateUserAsync();
        var item = await user.CreateItemAsync("To delete", TestUser.Jpeg());
        var original = Assert.Single(item.Photos).OriginalUrl;
        using var storage = new HttpClient();
        Assert.Equal(HttpStatusCode.OK, (await storage.GetAsync(original)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await user.Client.DeleteAsync($"/api/items/{item.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await storage.GetAsync(original)).StatusCode);
    }

    [Fact]
    public async Task TheNameIsOptional()
    {
        var user = await fixture.CreateUserAsync();

        var response = await user.Client.PostAsync("/api/items", TestUser.Form(null, null, ("city", "Vienna")));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = (await response.Content.ReadFromJsonAsync<ItemDetails>())!;
        Assert.Equal("", item.Name);

        var updated = await user.Client.PutAsJsonAsync($"/api/items/{item.Id}", new ItemInput(null, City: "Graz"));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
    }

    [Fact]
    public async Task CreatingWithAPhotoStoresTheOriginalAndQueuesIt()
    {
        var user = await fixture.CreateUserAsync();
        var queue = fixture.Factory.Services.GetRequiredService<QueueServiceClient>()
            .GetQueueClient(StorageIndexQueue.QueueName);
        await queue.ClearMessagesAsync();

        var item = await user.CreateItemAsync("With photo", TestUser.Jpeg());

        var photo = Assert.Single(item.Photos);
        Assert.Equal(IndexStatus.Pending, photo.Status);
        Assert.Null(photo.Side);
        Assert.Null(photo.ThumbnailUrl);
        Assert.Null(photo.NormalizedUrl);
        Assert.Equal(TestUser.Jpeg(), await Storage.GetByteArrayAsync(photo.OriginalUrl));
        var message = (await queue.ReceiveMessageAsync()).Value;
        Assert.Contains(photo.Id.ToString(), message.Body.ToString());

        var summary = Assert.Single((await user.GetAsync<ItemPage>("/api/items")).Items);
        Assert.Equal(1, summary.PhotoCount);
        Assert.Null(summary.ThumbnailUrl);
    }

    [Fact]
    public async Task PhotosCanBeAddedLaterAndRemoved()
    {
        var user = await fixture.CreateUserAsync();
        var item = await user.CreateItemAsync("Bag", TestUser.Jpeg(1));

        using var added = await user.Client.PostAsync($"/api/items/{item.Id}/photos", TestUser.Form(
            null, TestUser.Jpeg(2), ("side", "front"), ("corners", "0,0, 1,0, 1,0.5, 0,0.5")));

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var photos = (await added.Content.ReadFromJsonAsync<ItemDetails>(ApiFixture.Json))!.Photos;
        Assert.Equal(2, photos.Count);
        Assert.Equal(PhotoSide.Front, photos[0].Side); // the front side comes first
        await fixture.WithDatabaseAsync(async context =>
        {
            var stored = await context.ItemPhotos.IgnoreQueryFilters().SingleAsync(p => p.Id == photos[0].Id);
            Assert.Equal([0, 0, 1, 0, 1, 0.5, 0, 0.5], stored.Corners!);
        });

        Assert.Equal(HttpStatusCode.NoContent,
            (await user.Client.DeleteAsync($"/api/photos/{photos[0].Id}")).StatusCode);

        Assert.Equal(photos[1].Id, Assert.Single((await user.GetAsync<ItemDetails>($"/api/items/{item.Id}")).Photos).Id);
        Assert.Equal(HttpStatusCode.NotFound, (await Storage.GetAsync(photos[0].OriginalUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await user.Client.DeleteAsync($"/api/photos/{photos[0].Id}")).StatusCode);
    }

    [Fact]
    public async Task ListShowsTheThumbnailOfTheFrontPhoto()
    {
        var user = await fixture.CreateUserAsync();
        var item = await user.CreateItemAsync("Bag", TestUser.Jpeg());
        await user.Client.PostAsync($"/api/items/{item.Id}/photos", TestUser.Form(null, TestUser.Jpeg(), ("side", "Front")));

        // Indexing, which makes thumbnails, comes in a later step.
        await fixture.WithDatabaseAsync(async context =>
        {
            foreach (var photo in await context.ItemPhotos.IgnoreQueryFilters().Where(p => p.ItemId == item.Id).ToListAsync())
            {
                photo.ThumbnailBlob = photo.Side == PhotoSide.Front ? "front.jpg" : "untagged.jpg";
            }

            await context.SaveChangesAsync();
        });

        var summary = Assert.Single((await user.GetAsync<ItemPage>("/api/items")).Items);
        Assert.EndsWith("/thumbnails/front.jpg", summary.ThumbnailUrl!.AbsolutePath);
        Assert.Contains("sig=", summary.ThumbnailUrl.Query);
    }

    [Theory]
    [InlineData("cafe")]
    [InlineData("CAFÉ")]
    [InlineData("afé cr")]
    [InlineData("  creme  ")]
    public async Task NameFilterIgnoresCaseAndAccentsAndMatchesParts(string filter)
    {
        var user = await fixture.CreateUserAsync();
        await user.CreateItemAsync("Café Crème");
        await user.CreateItemAsync("Hotel Roma");

        Assert.Equal(["Café Crème"], await user.NamesAsync($"?name={Uri.EscapeDataString(filter)}"));
    }

    [Fact]
    public async Task NameFilterFindsPolishLettersAndTakesWildcardsLiterally()
    {
        var user = await fixture.CreateUserAsync();
        foreach (var name in new[] { "Żółć Łódź", "100% cane", "a_b", "axb", @"back\slash" })
        {
            await user.CreateItemAsync(name);
        }

        async Task Finds(string filter, params string[] expected) =>
            Assert.Equal(expected, await user.NamesAsync($"?name={Uri.EscapeDataString(filter)}"));

        await Finds("zolc lodz", "Żółć Łódź");
        await Finds("%", "100% cane");
        await Finds("a_b", "a_b");
        await Finds(@"k\s", @"back\slash");
        await Finds("nothing like this");
    }

    [Fact]
    public async Task ListCanBeFilteredByPhotoSortedAndPaged()
    {
        var user = await fixture.CreateUserAsync();
        await user.CreateItemAsync("beta");
        await user.CreateItemAsync("Álpha", TestUser.Jpeg());
        await user.CreateItemAsync("Gamma");

        Assert.Equal(["Gamma", "Álpha", "beta"], await user.NamesAsync());
        Assert.Equal(["beta", "Álpha", "Gamma"], await user.NamesAsync("?sort=oldest"));
        Assert.Equal(["Álpha", "beta", "Gamma"], await user.NamesAsync("?sort=Name"));
        Assert.Equal(["Álpha"], await user.NamesAsync("?hasPhoto=true"));
        Assert.Equal(["Gamma", "beta"], await user.NamesAsync("?hasPhoto=false"));
        Assert.Equal(["beta"], await user.NamesAsync("?hasPhoto=false&name=ET"));

        var second = await user.GetAsync<ItemPage>("/api/items?sort=name&pageSize=2&page=2");
        Assert.Equal((3, 2, 2), (second.Total, second.Page, second.PageSize));
        Assert.Equal("Gamma", Assert.Single(second.Items).Name);
        Assert.Empty((await user.GetAsync<ItemPage>($"/api/items?page={int.MaxValue}")).Items);
    }

    [Fact]
    public async Task StatsCountTheItemsAndTheShareWithPhotos()
    {
        var user = await fixture.CreateUserAsync();
        var empty = await user.GetAsync<CollectionStats>("/api/stats");
        Assert.Equal((0, 0, 0d), (empty.ItemCount, empty.ItemsWithPhotos, empty.ShareWithPhotos));
        Assert.True(empty.DatabaseBytes > 0);

        await user.CreateItemAsync("one", TestUser.Jpeg());
        await user.CreateItemAsync("two");
        await user.CreateItemAsync("three");
        await user.CreateItemAsync("four");
        var deleted = await user.CreateItemAsync("deleted", TestUser.Jpeg());
        await user.Client.DeleteAsync($"/api/items/{deleted.Id}");

        var stats = await user.GetAsync<CollectionStats>("/api/stats");
        Assert.Equal((4, 1, 0.25), (stats.ItemCount, stats.ItemsWithPhotos, stats.ShareWithPhotos));
    }

    [Fact]
    public async Task UsersCannotSeeOrTouchEachOthersData()
    {
        var owner = await fixture.CreateUserAsync();
        var other = await fixture.CreateUserAsync();
        var item = await owner.CreateItemAsync("Private", TestUser.Jpeg());
        var photo = item.Photos[0].Id;

        Assert.Empty(await other.NamesAsync());
        Assert.Empty(await other.NamesAsync("?name=Private"));
        Assert.Equal(0, (await other.GetAsync<CollectionStats>("/api/stats")).ItemCount);
        HttpResponseMessage[] responses =
        [
            await other.Client.GetAsync($"/api/items/{item.Id}"),
            await other.Client.PutAsJsonAsync($"/api/items/{item.Id}", new ItemInput("Stolen")),
            await other.Client.DeleteAsync($"/api/items/{item.Id}"),
            await other.Client.PostAsync($"/api/items/{item.Id}/photos", TestUser.Form(null, TestUser.Jpeg())),
            await other.Client.DeleteAsync($"/api/photos/{photo}"),
        ];
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));

        var unchanged = await owner.GetAsync<ItemDetails>($"/api/items/{item.Id}");
        Assert.Equal("Private", unchanged.Name);
        Assert.Equal(photo, Assert.Single(unchanged.Photos).Id);
        Assert.Equal(TestUser.Jpeg(), await Storage.GetByteArrayAsync(unchanged.Photos[0].OriginalUrl));
    }

    [Theory]
    [InlineData("yearAcquired", "Bag", "yearAcquired", "1500")]
    [InlineData("description", "Bag", "description", "LONG")]
    [InlineData("countryCode", "Bag", "countryCode", "Austria")]
    [InlineData("countryCode", "Bag", "countryCode", "at")]
    public async Task CreatingRejectsBadInput(string errorField, string? name, string? field, string? value)
    {
        var user = await fixture.CreateUserAsync();
        var fields = field is null
            ? Array.Empty<(string, string)>()
            : [(field, value == "LONG" ? new string('x', CatalogValidation.LongTextMaxLength + 1) : value!)];

        using var response = await user.Client.PostAsync("/api/items", TestUser.Form(name, TestUser.Jpeg(), fields));

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, errorField);
        Assert.Empty(await user.NamesAsync());
    }

    [Theory]
    [InlineData("photo", "GIF", null, null)]
    [InlineData("photo", "HUGE", null, null)]
    [InlineData("side", "JPEG", "side", "1")]
    [InlineData("side", "JPEG", "side", "Top")]
    [InlineData("corners", "JPEG", "corners", "0,0,1,0,1,1")]
    [InlineData("corners", "JPEG", "corners", "0,0,1,0,1,1,0,2")]
    [InlineData("corners", "JPEG", "corners", "0,0,1,0,1,1,0,NaN")]
    public async Task UploadRejectsBadPhotos(string errorField, string kind, string? field, string? value)
    {
        var user = await fixture.CreateUserAsync();
        var item = await user.CreateItemAsync("Bag");
        var content = kind switch
        {
            "GIF" => "GIF89a..."u8.ToArray(),
            "HUGE" => [.. TestUser.Jpeg(), .. new byte[PhotoFile.MaxBytes]],
            _ => TestUser.Jpeg(),
        };
        var fields = field is null ? Array.Empty<(string, string)>() : [(field, value!)];

        using var response = await user.Client.PostAsync(
            $"/api/items/{item.Id}/photos", TestUser.Form(null, content, fields));

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, errorField);
        Assert.Empty((await user.GetAsync<ItemDetails>($"/api/items/{item.Id}")).Photos);
    }

    [Fact]
    public async Task ItemsCanBeFilteredAndCountedByCountry()
    {
        var user = await fixture.CreateUserAsync();
        using var other = await user.Client.PostAsync("/api/items", TestUser.Form("Wiener", null, ("countryCode", "AT")));
        await user.Client.PostAsync("/api/items", TestUser.Form("Alpen", null, ("countryCode", "AT")));
        await user.Client.PostAsync("/api/items", TestUser.Form("Kraków", null, ("countryCode", "PL")));
        await user.CreateItemAsync("Nowhere");

        Assert.Equal(["Alpen", "Wiener"], await user.NamesAsync("?country=AT&sort=name"));
        Assert.Equal(["Nowhere"], await user.NamesAsync("?country=none"));
        Assert.Equal(4, (await user.GetAsync<ItemPage>("/api/items")).Total);
        Assert.Equal(
            [("AT", 2), ("PL", 1), (null, 1)],
            (await user.GetAsync<CountryCount[]>("/api/countries")).Select(c => (c.Code, c.Count)));

        // Back to "not set".
        var id = (await other.Content.ReadFromJsonAsync<ItemDetails>(ApiFixture.Json))!.Id;
        await user.Client.PutAsJsonAsync($"/api/items/{id}", new ItemInput("Wiener"));
        Assert.Equal(["Nowhere", "Wiener"], await user.NamesAsync("?country=none&sort=name"));

        // Other users' items are not counted.
        var stranger = await fixture.CreateUserAsync();
        Assert.Empty(await stranger.GetAsync<CountryCount[]>("/api/countries"));
    }

    [Theory]
    [InlineData("?sort=price", "sort")]
    [InlineData("?sort=1", "sort")]
    [InlineData("?page=0", "page")]
    [InlineData("?pageSize=101", "pageSize")]
    [InlineData("?name=%00", "name")]
    [InlineData("?country=Austria", "country")]
    public async Task ListRejectsBadParameters(string query, string errorField)
    {
        var user = await fixture.CreateUserAsync();

        using var response = await user.Client.GetAsync("/api/items" + query);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, errorField);
    }

    [Fact]
    public async Task OtherErrorsAreProblemDetailsToo()
    {
        var user = await fixture.CreateUserAsync();
        var item = await user.CreateItemAsync("Bag");

        await AssertProblemAsync(
            await user.Client.PutAsJsonAsync($"/api/items/{item.Id}", new ItemInput("Bag", CountryCode: "Austria")),
            HttpStatusCode.BadRequest, "countryCode");
        await AssertProblemAsync(
            await user.Client.PostAsync($"/api/items/{item.Id}/photos", TestUser.Form("no photo")),
            HttpStatusCode.BadRequest, "photo");
        // Forms without any of the expected fields.
        await AssertProblemAsync(
            await user.Client.PostAsync($"/api/items/{item.Id}/photos", TestUser.Form(null, null, ("colour", "red"))),
            HttpStatusCode.BadRequest, "photo");
        await AssertProblemAsync(
            await user.Client.PutAsync($"/api/items/{item.Id}", new StringContent("{", null, "application/json")),
            HttpStatusCode.BadRequest);
        await AssertProblemAsync(
            await user.Client.GetAsync($"/api/items/{Guid.NewGuid()}"), HttpStatusCode.NotFound);
        await AssertProblemAsync(await user.Client.GetAsync("/api/nothing"), HttpStatusCode.NotFound);
        await AssertProblemAsync(await user.Client.GetAsync("/api/items?page=two"), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task HealthAndApiDescriptionAreAvailable()
    {
        var client = fixture.Factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        var description = await client.GetStringAsync("/openapi/v1.json");
        foreach (var path in new[] { "/api/items", "/api/items/{id}", "/api/items/{id}/photos", "/api/photos/{id}", "/api/stats" })
        {
            Assert.Contains($"\"{path}\"", description);
        }

        Assert.Contains("swagger", await client.GetStringAsync("/swagger/index.html"), StringComparison.OrdinalIgnoreCase);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string? field = null)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(status == response.StatusCode, $"{(int)response.StatusCode}: {body}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        if (field is not null)
        {
            Assert.Contains($"\"{field}\":", body);
            if (body.Contains("\"errors\":", StringComparison.Ordinal) && !body.Contains("\"$.", StringComparison.Ordinal))
            {
                ProblemAsserts.FieldHasCodes(body, field);
            }
        }
    }
}
