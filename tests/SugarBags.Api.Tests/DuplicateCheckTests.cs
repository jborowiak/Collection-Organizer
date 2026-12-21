using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SugarBags.Application.Catalog;
using SugarBags.Application.DuplicateDetection;
using SugarBags.Application.Storage;
using SugarBags.Domain;

namespace SugarBags.Api.Tests;

[Collection(IndexingCollection.Name)]
public class DuplicateCheckTests(IndexingFixture fixture)
{
    private static readonly HttpClient Storage = new();

    private static async Task<ItemDetails> CreateIndexedAsync(TestUser user, string name, byte[] photo)
    {
        var item = await user.CreateItemAsync(name, photo);
        var start = Stopwatch.GetTimestamp();
        while (item.Photos[0].Status != IndexStatus.Indexed)
        {
            Assert.True(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(60), "Not indexed in time.");
            await Task.Delay(100);
            item = await user.GetAsync<ItemDetails>($"/api/items/{item.Id}");
        }

        return item;
    }

    private static async Task<CheckResult> CheckAsync(
        TestUser user, byte[]? photo = null, string? name = null, params (string, string)[] fields)
    {
        using var response = await user.Client.PostAsync("/api/duplicate-checks", TestUser.Form(name, photo, fields));
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<CheckResult>(ApiFixture.Json))!;
    }

    private static Task<HttpResponseMessage> DecideAsync(TestUser user, Guid check, string decision, Guid? item = null) =>
        user.Client.PostAsJsonAsync($"/api/duplicate-checks/{check}/decision", new { decision, itemId = item });

    private async Task<DuplicateCheck> StoredAsync(Guid checkId)
    {
        DuplicateCheck? check = null;
        await fixture.WithDatabaseAsync(async context => check = await context.DuplicateChecks
            .IgnoreQueryFilters().AsNoTracking().Include(c => c.Candidates.OrderBy(x => x.Rank))
            .SingleAsync(c => c.Id == checkId));
        return check!;
    }

    private static async Task AssertInvalidAsync(HttpResponseMessage response, string field)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{(int)response.StatusCode}: {body}");
        Assert.Contains($"\"{field}\":", body);
        ProblemAsserts.FieldHasCodes(body, field);
    }

    [Fact]
    public async Task PhotoFindsTheSameBagByItsPicture()
    {
        var user = await fixture.CreateUserAsync();
        var same = await CreateIndexedAsync(user, "Same", BagPhotos.Bag(1));
        await CreateIndexedAsync(user, "Different", BagPhotos.Bag(2));

        var result = await CheckAsync(user, BagPhotos.Bag(1));

        var best = result.Candidates[0];
        Assert.Equal((same.Id, "Same", 1, MatchMode.Visual, ConfidenceTier.High),
            (best.ItemId, best.Name, best.Rank, best.MatchMode, best.Tier));
        Assert.NotNull(best.ThumbnailUrl);
        Assert.All(result.Candidates.Skip(1), c => Assert.True(c.Tier < ConfidenceTier.High && c.Score < best.Score));

        // Everything shown is recorded, with the signals behind it.
        var stored = await StoredAsync(result.CheckId);
        Assert.Equal(result.Candidates.Select(c => c.ItemId), stored.Candidates.Select(c => c.ItemId));
        Assert.True(stored.Candidates[0].Inliers >= 50, $"{stored.Candidates[0].Inliers} inliers");
        Assert.True(stored.Candidates[0].VisualScore > 0.99);
        Assert.Equal(best.Score, stored.Candidates[0].FinalScore, 6);
        Assert.NotNull(stored.QueryBlob);
        Assert.Null(stored.Decision);
    }

    [Fact]
    public async Task ASecondPhotoTakenAtAnAngleStillFindsTheBag()
    {
        var user = await fixture.CreateUserAsync();
        var same = await CreateIndexedAsync(user, "Same", BagPhotos.Bag(3));
        await CreateIndexedAsync(user, "Different", BagPhotos.Bag(4));

        var result = await CheckAsync(user, BagPhotos.Bag(3, angle: 12));

        Assert.Equal(same.Id, result.Candidates[0].ItemId);
        Assert.Equal(MatchMode.Visual, result.Candidates[0].MatchMode);
    }

    [Fact]
    public async Task ItemWithoutPhotoIsFoundByNameAndNeverCalledVeryLikely()
    {
        var user = await fixture.CreateUserAsync();
        var bare = await user.CreateItemAsync("Café Aurora");
        var other = await CreateIndexedAsync(user, "Hotel Roma", BagPhotos.Bag(5));

        var result = await CheckAsync(user, BagPhotos.Bag(6), "cafe aurora");

        var byName = Assert.Single(result.Candidates, c => c.ItemId == bare.Id);
        Assert.Equal((MatchMode.NameOnly, ConfidenceTier.Medium), (byName.MatchMode, byName.Tier));
        Assert.Equal(1.0, byName.Score, 6);
        Assert.Null(byName.ThumbnailUrl);
        Assert.DoesNotContain(result.Candidates, c => c.ItemId == other.Id && c.MatchMode == MatchMode.NameOnly);
        Assert.Equal(MatchMode.NameOnly, (await StoredAsync(result.CheckId)).Candidates[0].MatchMode);
    }

    [Fact]
    public async Task APhotoAndAMatchingNameAddUp()
    {
        var user = await fixture.CreateUserAsync();
        var item = await CreateIndexedAsync(user, "Pasticceria Nero", BagPhotos.Bag(7));

        var alone = await CheckAsync(user, BagPhotos.Bag(7));
        var named = await CheckAsync(user, BagPhotos.Bag(7), "Pasticceria Nero");

        Assert.Equal(item.Id, named.Candidates[0].ItemId);
        Assert.Equal(alone.Candidates[0].Score + 0.10, named.Candidates[0].Score, 4);
    }

    [Fact]
    public async Task NameOnlyCheckToleratesTyposAndMissingAccentsAndIsCappedAtSimilar()
    {
        var user = await fixture.CreateUserAsync();
        var withPhoto = await CreateIndexedAsync(user, "Kawiarnia Pod Lipą", BagPhotos.Bag(8));
        var bare = await user.CreateItemAsync("Kawiarnia Pod Lipami");
        await user.CreateItemAsync("Hotel Belvedere");

        var result = await CheckAsync(user, name: "kawiarnia pod lipa");

        Assert.Equal([withPhoto.Id, bare.Id], result.Candidates.Select(c => c.ItemId));
        Assert.All(result.Candidates, c =>
        {
            Assert.Equal(MatchMode.NameOnly, c.MatchMode);
            Assert.True(c.Tier <= ConfidenceTier.Medium);
        });
        Assert.Equal(ConfidenceTier.Medium, result.Candidates[0].Tier);
        var typo = await CheckAsync(user, name: "Hotel Belvadere");
        Assert.Equal("Hotel Belvedere", Assert.Single(typo.Candidates).Name);
        var stored = await StoredAsync(result.CheckId);
        Assert.Null(stored.QueryBlob);
        Assert.Equal("kawiarnia pod lipa", stored.QueryName);
        Assert.All(stored.Candidates, c => Assert.Null(c.VisualScore));
    }

    [Fact]
    public async Task NothingSimilarGivesAnEmptyList()
    {
        var user = await fixture.CreateUserAsync();

        Assert.Empty((await CheckAsync(user, BagPhotos.Bag(9), "Anything")).Candidates);

        await user.CreateItemAsync("Hotel Roma");
        Assert.Empty((await CheckAsync(user, name: "Zur Post")).Candidates);
    }

    [Fact]
    public async Task AtMostTenCandidatesAreShown()
    {
        var user = await fixture.CreateUserAsync();
        for (var i = 1; i <= 14; i++)
        {
            await user.CreateItemAsync($"Cafe Central {i}");
        }

        var result = await CheckAsync(user, name: "Cafe Central");

        Assert.Equal(Enumerable.Range(1, 10), result.Candidates.Select(c => c.Rank));
    }

    [Fact]
    public async Task OnlyOwnUndeletedItemsAreCandidates()
    {
        var owner = await fixture.CreateUserAsync();
        var other = await fixture.CreateUserAsync();
        var item = await CreateIndexedAsync(owner, "Private Cafe", BagPhotos.Bag(10));

        Assert.Empty((await CheckAsync(other, BagPhotos.Bag(10), "Private Cafe")).Candidates);

        await owner.Client.DeleteAsync($"/api/items/{item.Id}");
        Assert.Empty((await CheckAsync(owner, BagPhotos.Bag(10), "Private Cafe")).Candidates);
    }

    [Fact]
    public async Task RejectsAnEmptyOrUnusableRequest()
    {
        var user = await fixture.CreateUserAsync();
        Task<HttpResponseMessage> Post(MultipartFormDataContent form) =>
            user.Client.PostAsync("/api/duplicate-checks", form);

        await AssertInvalidAsync(await Post(TestUser.Form(null, null, ("colour", "red"))), "photo");
        await AssertInvalidAsync(await Post(TestUser.Form("   ")), "photo");
        await AssertInvalidAsync(await Post(TestUser.Form(new string('x', 201))), "name");
        await AssertInvalidAsync(await Post(TestUser.Form(null, "GIF89a"u8.ToArray())), "photo");
        // Starts like a JPEG but cannot be decoded.
        await AssertInvalidAsync(await Post(TestUser.Form(null, TestUser.Jpeg())), "photo");
        await AssertInvalidAsync(
            await Post(TestUser.Form(null, BagPhotos.Bag(1), ("corners", "0,0,0,0,0,0,0,0"))), "photo");
        await AssertInvalidAsync(
            await Post(TestUser.Form(null, BagPhotos.Bag(1), ("corners", "1,2,3"))), "corners");
        await fixture.WithDatabaseAsync(async context => Assert.Equal(0, await context.DuplicateChecks
            .IgnoreQueryFilters().CountAsync(c => c.Collection!.OwnerId == user.Id)));
    }

    [Fact]
    public async Task DecisionsAreRecorded()
    {
        var user = await fixture.CreateUserAsync();
        var other = await fixture.CreateUserAsync();
        var item = await user.CreateItemAsync("Hotel Roma");
        var foreign = await other.CreateItemAsync("Elsewhere");
        var check = (await CheckAsync(user, name: "Hotel Roma")).CheckId;

        Assert.Equal(HttpStatusCode.NoContent, (await DecideAsync(user, check, "duplicate", item.Id)).StatusCode);
        var stored = await StoredAsync(check);
        Assert.Equal((CheckDecision.Duplicate, item.Id), (stored.Decision, stored.ResultItemId));

        // The user may change their mind.
        Assert.Equal(HttpStatusCode.NoContent, (await DecideAsync(user, check, "New")).StatusCode);
        stored = await StoredAsync(check);
        Assert.Equal(CheckDecision.New, stored.Decision);
        Assert.Null(stored.ResultItemId);

        await AssertInvalidAsync(await DecideAsync(user, check, "maybe"), "decision");
        await AssertInvalidAsync(await DecideAsync(user, check, "1"), "decision");
        await AssertInvalidAsync(await DecideAsync(user, check, "duplicate", foreign.Id), "itemId");
        Assert.Equal(HttpStatusCode.NotFound, (await DecideAsync(user, Guid.NewGuid(), "new")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await DecideAsync(other, check, "duplicate")).StatusCode);
        Assert.Equal(CheckDecision.New, (await StoredAsync(check)).Decision);
    }

    [Fact]
    public async Task ThePhotoOfACheckBecomesTheNewItemsPhoto()
    {
        var user = await fixture.CreateUserAsync();
        var other = await fixture.CreateUserAsync();
        var photo = BagPhotos.Bag(11);
        const string corners = "0.1,0.3,0.9,0.3,0.9,0.7,0.1,0.7";
        var check = (await CheckAsync(user, photo, null, ("corners", corners))).CheckId;
        await DecideAsync(user, check, "new");

        await AssertInvalidAsync(
            await other.Client.PostAsync("/api/items", TestUser.Form("Mine now", null, ("checkId", check.ToString()))),
            "checkId");
        await AssertInvalidAsync(
            await user.Client.PostAsync("/api/items", TestUser.Form("Both", photo, ("checkId", check.ToString()))),
            "checkId");

        using var created = await user.Client.PostAsync(
            "/api/items", TestUser.Form("New bag", null, ("checkId", check.ToString())));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var item = (await created.Content.ReadFromJsonAsync<ItemDetails>(ApiFixture.Json))!;
        var first = Assert.Single(item.Photos);
        Assert.Equal(photo, await Storage.GetByteArrayAsync(first.OriginalUrl));
        var stored = await StoredAsync(check);
        Assert.Equal((CheckDecision.New, item.Id), (stored.Decision, stored.ResultItemId));
        await fixture.WithDatabaseAsync(async context => Assert.Equal(
            new double[] { 0.1, 0.3, 0.9, 0.3, 0.9, 0.7, 0.1, 0.7 },
            (await context.ItemPhotos.IgnoreQueryFilters().SingleAsync(p => p.Id == first.Id)).Corners!));

        // It is indexed like any upload, and found from then on.
        var start = Stopwatch.GetTimestamp();
        while ((await CheckAsync(user, photo)).Candidates.All(c => c.MatchMode != MatchMode.Visual))
        {
            Assert.True(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(60), "Not indexed in time.");
            await Task.Delay(200);
        }

        // Confirming "new" afterwards keeps the link, and the check cannot create a second item.
        await DecideAsync(user, check, "new");
        Assert.Equal(item.Id, (await StoredAsync(check)).ResultItemId);
        await AssertInvalidAsync(
            await user.Client.PostAsync("/api/items", TestUser.Form("Again", null, ("checkId", check.ToString()))),
            "checkId");
    }

    [Fact]
    public async Task ACheckByNameCreatesAnItemWithoutPhotoAndAnExpiredPhotoIsReported()
    {
        var user = await fixture.CreateUserAsync();
        var byName = (await CheckAsync(user, name: "Zur Post")).CheckId;
        using var created = await user.Client.PostAsync(
            "/api/items", TestUser.Form("Zur Post", null, ("checkId", byName.ToString())));
        Assert.Empty((await created.Content.ReadFromJsonAsync<ItemDetails>(ApiFixture.Json))!.Photos);

        var expired = (await CheckAsync(user, BagPhotos.Bag(12))).CheckId;
        // What the storage's lifecycle rule does after some days.
        await fixture.Factory.Services.GetRequiredService<IPhotoStorage>()
            .DeleteAsync(PhotoContainer.Queries, (await StoredAsync(expired)).QueryBlob!);

        await AssertInvalidAsync(
            await user.Client.PostAsync("/api/items", TestUser.Form("Late", null, ("checkId", expired.ToString()))),
            "checkId");
        await AssertInvalidAsync(
            await user.Client.PostAsync("/api/items", TestUser.Form("None", null, ("checkId", Guid.NewGuid().ToString()))),
            "checkId");
        Assert.Equal(["Zur Post"], await user.NamesAsync());
    }

    [Fact]
    public async Task SearchByPhotoRecordsNothing()
    {
        var user = await fixture.CreateUserAsync();
        var item = await CreateIndexedAsync(user, "Searched", BagPhotos.Bag(13));

        using var response = await user.Client.PostAsync("/api/search/by-photo", TestUser.Form(null, BagPhotos.Bag(13)));

        var result = (await response.Content.ReadFromJsonAsync<SearchResult>(ApiFixture.Json))!;
        Assert.Equal(item.Id, result.Candidates[0].ItemId);
        await fixture.WithDatabaseAsync(async context => Assert.Equal(0, await context.DuplicateChecks
            .IgnoreQueryFilters().CountAsync(c => c.Collection!.OwnerId == user.Id)));
        Assert.Equal(["Searched"], await user.NamesAsync());
        await AssertInvalidAsync(
            await user.Client.PostAsync("/api/search/by-photo", TestUser.Form("only a name")), "photo");
    }

    [Fact]
    public async Task CornersAreSuggestedAndCanBeSentBack()
    {
        var user = await fixture.CreateUserAsync();
        async Task<DetectedCorners> Detect(byte[] photo)
        {
            using var response = await user.Client.PostAsync("/api/images/detect-corners", TestUser.Form(null, photo));
            return (await response.Content.ReadFromJsonAsync<DetectedCorners>(ApiFixture.Json))!;
        }

        var found = await Detect(BagPhotos.Bag(14));

        Assert.True(found.Found);
        // The bag spans 150..750 of 900 and 200..390 of 600 pixels.
        double[] expected = [0.167, 0.333, 0.833, 0.333, 0.833, 0.650, 0.167, 0.650];
        Assert.All(expected.Zip(found.Corners), pair => Assert.InRange(pair.Second, pair.First - 0.04, pair.First + 0.04));
        var text = string.Join(",", found.Corners.Select(c => c.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        await CheckAsync(user, BagPhotos.Bag(14), null, ("corners", text));

        var nothing = await Detect(BagPhotos.PlainTable());
        Assert.False(nothing.Found);
        Assert.Equal([0, 0, 1, 0, 1, 1, 0, 1], nothing.Corners);
        await AssertInvalidAsync(
            await user.Client.PostAsync("/api/images/detect-corners", TestUser.Form(null, TestUser.Jpeg())), "photo");
        await AssertInvalidAsync(
            await user.Client.PostAsync("/api/images/detect-corners", TestUser.Form("no photo")), "photo");
    }
}
