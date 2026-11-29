using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using SugarBags.Application.Catalog;

namespace SugarBags.Api.Tests;

/// <summary>The "From" field of items and the list of people behind it (FR-08, FR-09).</summary>
[Collection(ApiCollection.Name)]
public sealed class PeopleTests(ApiFixture fixture)
{
    private static string Unique(string name) => $"{name} {Guid.NewGuid():N}";

    private static async Task<ItemDetails> CreateFromAsync(TestUser user, string item, string? from)
    {
        var fields = from is null ? Array.Empty<(string, string)>() : [("from", from)];
        using var response = await user.Client.PostAsync("/api/items", TestUser.Form(item, null, fields));
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ItemDetails>(ApiFixture.Json))!;
    }

    private static async Task<PersonSummary?> FindAsync(TestUser user, string name) =>
        (await user.GetAsync<PersonSummary[]>("/api/people"))
        .SingleOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static Task<HttpResponseMessage> UpdateAsync(TestUser user, ItemDetails item, string? from) =>
        user.Client.PutAsJsonAsync($"/api/items/{item.Id}", new ItemInput(item.Name, From: from));

    [Fact]
    public async Task From_is_optional()
    {
        var user = await fixture.CreateUserAsync();

        var item = await CreateFromAsync(user, "No giver", null);

        Assert.Null(item.From);
    }

    [Fact]
    public async Task A_new_name_adds_a_person_and_the_same_name_is_reused_ignoring_case()
    {
        var user = await fixture.CreateUserAsync();
        var name = Unique("Anna Łąka");

        var first = await CreateFromAsync(user, "First", $"  {name}  ");
        var second = await CreateFromAsync(user, "Second", name.ToUpperInvariant());

        Assert.Equal(name, first.From);
        Assert.Equal(name, second.From);
        Assert.Equal(2, (await FindAsync(user, name))!.ItemCount);
    }

    [Fact]
    public async Task Updating_an_item_can_change_and_clear_the_person()
    {
        var user = await fixture.CreateUserAsync();
        var old = Unique("Old");
        var next = Unique("Next");
        var item = await CreateFromAsync(user, "Bag", old);

        using var changed = await UpdateAsync(user, item, next);
        Assert.Equal(next, (await changed.Content.ReadFromJsonAsync<ItemDetails>(ApiFixture.Json))!.From);
        Assert.Equal(0, (await FindAsync(user, old))!.ItemCount);

        using var cleared = await UpdateAsync(user, item, " ");
        Assert.Null((await cleared.Content.ReadFromJsonAsync<ItemDetails>(ApiFixture.Json))!.From);
        Assert.Equal(0, (await FindAsync(user, next))!.ItemCount);
    }

    [Fact]
    public async Task Requests_at_once_with_the_same_new_name_add_one_person()
    {
        var user = await fixture.CreateUserAsync();
        var name = Unique("Together");

        var items = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => CreateFromAsync(user, $"Bag {i}", name)));

        Assert.All(items, i => Assert.Equal(name, i.From));
        Assert.Equal(6, (await FindAsync(user, name))!.ItemCount);
    }

    [Fact]
    public async Task Renaming_changes_it_on_the_items_and_refuses_a_taken_or_empty_name()
    {
        var user = await fixture.CreateUserAsync();
        var name = Unique("Marek");
        var other = Unique("Other");
        var item = await CreateFromAsync(user, "Bag", name);
        await CreateFromAsync(user, "Bag 2", other);
        var person = (await FindAsync(user, name))!;
        var url = $"/api/people/{person.Id}";

        Assert.Equal(HttpStatusCode.Conflict,
            (await user.Client.PutAsJsonAsync(url, new { name = other.ToLowerInvariant() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await user.Client.PutAsJsonAsync(url, new { name = "  " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await user.Client.PutAsJsonAsync(url, new { name = new string('x', 201) })).StatusCode);
        // Only upper and lower case differ: allowed.
        Assert.Equal(HttpStatusCode.NoContent,
            (await user.Client.PutAsJsonAsync(url, new { name = name.ToUpperInvariant() })).StatusCode);
        var renamed = Unique("Marek K.");
        Assert.Equal(HttpStatusCode.NoContent, (await user.Client.PutAsJsonAsync(url, new { name = renamed })).StatusCode);

        Assert.Equal(renamed, (await user.GetAsync<ItemDetails>($"/api/items/{item.Id}")).From);
        Assert.Equal(HttpStatusCode.NotFound,
            (await user.Client.PutAsJsonAsync($"/api/people/{Guid.NewGuid()}", new { name = "Nobody" })).StatusCode);
    }

    [Fact]
    public async Task A_person_is_removed_only_without_items_and_deleted_items_do_not_count()
    {
        var user = await fixture.CreateUserAsync();
        var name = Unique("Ewa");
        var item = await CreateFromAsync(user, "Bag", name);
        var person = (await FindAsync(user, name))!;
        var url = $"/api/people/{person.Id}";

        Assert.Equal(HttpStatusCode.Conflict, (await user.Client.DeleteAsync(url)).StatusCode);
        Assert.NotNull(await FindAsync(user, name));

        Assert.Equal(HttpStatusCode.NoContent, (await user.Client.DeleteAsync($"/api/items/{item.Id}")).StatusCode);
        Assert.Equal(0, (await FindAsync(user, name))!.ItemCount);
        Assert.Equal(HttpStatusCode.NoContent, (await user.Client.DeleteAsync(url)).StatusCode);

        Assert.Null(await FindAsync(user, name));
        Assert.Equal(HttpStatusCode.NotFound, (await user.Client.DeleteAsync(url)).StatusCode);
        await fixture.WithDatabaseAsync(async context =>
        {
            var row = await context.Items.IgnoreQueryFilters().SingleAsync(i => i.Id == item.Id);
            Assert.Null(row.FromPersonId);
        });
    }

    [Fact]
    public async Task Users_see_and_change_only_their_own_people()
    {
        var alice = await fixture.CreateUserAsync();
        var bob = await fixture.CreateUserAsync();
        var name = Unique("Common");
        await CreateFromAsync(alice, "Alice's bag", name);
        var hers = (await FindAsync(alice, name))!;
        var url = $"/api/people/{hers.Id}";

        Assert.Empty(await bob.GetAsync<PersonSummary[]>("/api/people"));
        Assert.Equal(HttpStatusCode.NotFound,
            (await bob.Client.PutAsJsonAsync(url, new { name = "Taken over" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.Client.DeleteAsync(url)).StatusCode);

        // The same name in Bob's list is a person of his own.
        await CreateFromAsync(bob, "Bob's bag", name.ToUpperInvariant());
        var his = Assert.Single(await bob.GetAsync<PersonSummary[]>("/api/people"));
        Assert.NotEqual(hers.Id, his.Id);
        Assert.Equal((name.ToUpperInvariant(), 1), (his.Name, his.ItemCount));
        var after = Assert.Single(await alice.GetAsync<PersonSummary[]>("/api/people"));
        Assert.Equal((hers.Id, name, 1), (after.Id, after.Name, after.ItemCount));

        // Bob may rename his own to a name only Alice has.
        var onlyHers = Unique("Only Alice");
        await CreateFromAsync(alice, "Another", onlyHers);
        Assert.Equal(HttpStatusCode.NoContent,
            (await bob.Client.PutAsJsonAsync($"/api/people/{his.Id}", new { name = onlyHers })).StatusCode);
    }

    [Fact]
    public async Task A_name_that_is_too_long_is_refused()
    {
        var user = await fixture.CreateUserAsync();

        using var response = await user.Client.PostAsync(
            "/api/items", TestUser.Form("Bag", null, ("from", new string('x', 201))));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await user.NamesAsync());
    }
}
