using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SugarBags.Application.Catalog;
using SugarBags.Countries;

namespace SugarBags.Api;

/// <summary>The fields of "create item", sent as a form so that a photo can come along.</summary>
public sealed class CreateItemForm
{
    public string? Name { get; set; }

    public string? Description { get; set; }

    public string? CountryCode { get; set; }

    public string? City { get; set; }

    public int? YearAcquired { get; set; }

    public string? Tags { get; set; }

    public string? From { get; set; }

    public IFormFile? Photo { get; set; }

    public string? Side { get; set; }

    public string? Corners { get; set; }

    /// <summary>A duplicate check whose photo becomes the item's first photo; instead of a photo.</summary>
    public Guid? CheckId { get; set; }

    public ItemInput ToInput() => new(Name, Description, CountryCode, City, YearAcquired, Tags, From);
}

public sealed class AddPhotoForm
{
    public IFormFile? Photo { get; set; }

    public string? Side { get; set; }

    public string? Corners { get; set; }
}

/// <summary>The catalog part of architecture §7.</summary>
public static class CatalogEndpoints
{
    public static IEndpointRouteBuilder MapCatalog(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api").WithTags("Catalog");

        api.MapGet("/items", ListAsync);
        api.MapGet("/items/{id:guid}", GetAsync).WithName("GetItem");

        api.MapPost("/items", CreateAsync).AcceptsPhoto();
        api.MapPut("/items/{id:guid}", UpdateAsync);
        api.MapDelete("/items/{id:guid}", DeleteAsync);
        api.MapPost("/items/{id:guid}/photos", AddPhotoAsync).AcceptsPhoto();
        api.MapDelete("/photos/{id:guid}", DeletePhotoAsync);
        api.MapGet("/countries", async (ICatalogService catalog, CancellationToken cancellationToken) =>
            TypedResults.Ok(await catalog.ListCountriesAsync(cancellationToken)));
        api.MapGet("/stats", async (ICatalogService catalog, CancellationToken cancellationToken) =>
            TypedResults.Ok(await catalog.GetStatsAsync(cancellationToken)));

        return routes;
    }

    private static async Task<Results<Ok<ItemPage>, ValidationProblem>> ListAsync(
        ICatalogService catalog,
        string? name,
        bool? hasPhoto,
        string? sort,
        string? country,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = ItemQuery.DefaultPageSize)
    {
        var errors = new Dictionary<string, string[]>();
        var order = ItemSort.Newest;
        if (!string.IsNullOrWhiteSpace(sort))
        {
            var match = Enum.GetValues<ItemSort>()
                .Where(s => s.ToString().Equals(sort, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (match.Count == 1)
            {
                order = match[0];
            }
            else
            {
                errors["sort"] = ["One of newest, oldest, name."];
            }
        }

        if (page < 1)
        {
            errors["page"] = ["At least 1."];
        }

        if (pageSize is < 1 or > ItemQuery.MaxPageSize)
        {
            errors["pageSize"] = [$"From 1 to {ItemQuery.MaxPageSize}."];
        }

        if (country is not null && country != ItemQuery.NoCountry && !CountryList.IsValid(country))
        {
            errors["country"] = [$"A country code or {ItemQuery.NoCountry}."];
        }

        if (name?.Length > Domain.Item.NameMaxLength || name?.Contains('\0') == true)
        {
            errors["name"] = [$"At most {Domain.Item.NameMaxLength} characters."];
        }

        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok(await catalog.ListAsync(
                new ItemQuery(name, hasPhoto, order, page, pageSize, country), cancellationToken));
    }

    private static async Task<Results<Ok<ItemDetails>, NotFound>> GetAsync(
        Guid id, ICatalogService catalog, CancellationToken cancellationToken) =>
        await catalog.GetAsync(id, cancellationToken) is { } item ? TypedResults.Ok(item) : TypedResults.NotFound();

    private static async Task<Results<CreatedAtRoute<ItemDetails>, ValidationProblem>> CreateAsync(
        [FromForm] CreateItemForm? form, ICatalogService catalog, CancellationToken cancellationToken)
    {
        // Null when the request has none of the form's fields.
        form ??= new CreateItemForm();
        var input = form.ToInput();
        var errors = CatalogValidation.Check(input);
        NewPhoto? photo = null;
        if (form.Photo is not null && form.CheckId is not null)
        {
            errors["checkId"] = ["Send a photo or a check, not both."];
        }
        else if (form.Photo is not null)
        {
            var photoErrors = CatalogValidation.CheckPhoto(
                await Uploads.ReadAsync(form.Photo, cancellationToken), form.Side, form.Corners, out photo);
            foreach (var (field, messages) in photoErrors)
            {
                errors[field] = messages;
            }
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var result = await catalog.CreateAsync(input, photo, form.CheckId, cancellationToken);
        if (result.ItemId is not { } id)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["checkId"] = [result.CheckError!] });
        }

        var created = await catalog.GetAsync(id, cancellationToken);
        return TypedResults.CreatedAtRoute(created!, "GetItem", new { id });
    }

    private static async Task<Results<Ok<ItemDetails>, NotFound, ValidationProblem>> UpdateAsync(
        Guid id, ItemInput input, ICatalogService catalog, CancellationToken cancellationToken)
    {
        var errors = CatalogValidation.Check(input);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return await catalog.UpdateAsync(id, input, cancellationToken)
            ? TypedResults.Ok((await catalog.GetAsync(id, cancellationToken))!)
            : TypedResults.NotFound();
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        Guid id, ICatalogService catalog, CancellationToken cancellationToken) =>
        await catalog.DeleteAsync(id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<Created<ItemDetails>, NotFound, ValidationProblem>> AddPhotoAsync(
        Guid id, [FromForm] AddPhotoForm? form, ICatalogService catalog, CancellationToken cancellationToken)
    {
        if (form?.Photo is null)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["photo"] = ["A photo is required."] });
        }

        var errors = CatalogValidation.CheckPhoto(
            await Uploads.ReadAsync(form.Photo, cancellationToken), form.Side, form.Corners, out var photo);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        if (await catalog.AddPhotoAsync(id, photo!, cancellationToken) is null)
        {
            return TypedResults.NotFound();
        }

        // The whole item: the client shows all its photos.
        return TypedResults.Created($"/api/items/{id}", (await catalog.GetAsync(id, cancellationToken))!);
    }

    private static async Task<Results<NoContent, NotFound>> DeletePhotoAsync(
        Guid id, ICatalogService catalog, CancellationToken cancellationToken) =>
        await catalog.DeletePhotoAsync(id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();
}
