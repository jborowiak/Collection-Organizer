using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SugarBags.Application.Catalog;
using SugarBags.Application.DuplicateDetection;
using SugarBags.Application.Vision;
using SugarBags.Domain;

namespace SugarBags.Api;

public sealed class PhotoForm
{
    public IFormFile? Photo { get; set; }

    public string? Corners { get; set; }
}

public sealed class DuplicateCheckForm
{
    public IFormFile? Photo { get; set; }

    public string? Name { get; set; }

    public string? Corners { get; set; }
}

/// <param name="Decision">"Duplicate" or "New".</param>
/// <param name="ItemId">For a duplicate, the existing item.</param>
public sealed record DecisionRequest(string? Decision, Guid? ItemId = null);

/// <param name="Found">False when no bag was found; the corners are then those of the whole photo.</param>
/// <param name="Corners">Eight shares (0..1): x and y of four points, clockwise from the top left.</param>
public sealed record DetectedCorners(bool Found, IReadOnlyList<double> Corners);

public sealed record SearchResult(IReadOnlyList<MatchedItem> Candidates);

/// <summary>The duplicate-check part of architecture §7.</summary>
public static class DuplicateCheckEndpoints
{
    public static IEndpointRouteBuilder MapDuplicateChecks(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api").WithTags("Duplicate check");

        api.MapPost("/images/detect-corners", DetectCornersAsync).AcceptsPhoto();
        api.MapPost("/duplicate-checks", CheckAsync).AcceptsPhoto();
        api.MapPost("/duplicate-checks/{id:guid}/decision", DecideAsync);
        api.MapPost("/search/by-photo", SearchAsync).AcceptsPhoto();

        return routes;
    }

    private static async Task<Results<Ok<DetectedCorners>, ValidationProblem>> DetectCornersAsync(
        [FromForm] PhotoForm? form, IBagImagePreparer preparer, CancellationToken cancellationToken)
    {
        var (photo, errors) = await ReadPhotoAsync(form?.Photo, null, cancellationToken);
        if (photo is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        try
        {
            var corners = preparer.Prepare(photo.Content).Corners;
            return TypedResults.Ok(new DetectedCorners(
                corners is not null,
                corners is null
                    ? [0, 0, 1, 0, 1, 1, 0, 1]
                    : corners.SelectMany(p => new[] { Share(p.X), Share(p.Y) }).ToList()));
        }
        catch (UnusablePhotoException exception)
        {
            return Unusable(exception);
        }

        // Rounding errors must not push a value out of the range that uploads accept.
        static double Share(double value) => Math.Clamp(Math.Round(value, 5), 0, 1);
    }

    private static async Task<Results<Ok<CheckResult>, ValidationProblem>> CheckAsync(
        [FromForm] DuplicateCheckForm? form, IDuplicateCheckService checks, CancellationToken cancellationToken)
    {
        var name = form?.Name;
        var errors = new Dictionary<string, string[]>();
        if (name?.Trim().Length > Item.NameMaxLength || name?.Contains('\0') == true)
        {
            errors["name"] = [$"At most {Item.NameMaxLength} characters."];
        }

        NewPhoto? photo = null;
        if (form?.Photo is not null)
        {
            (photo, var photoErrors) = await ReadPhotoAsync(form.Photo, form.Corners, cancellationToken);
            foreach (var (field, messages) in photoErrors)
            {
                errors[field] = messages;
            }
        }
        else if (string.IsNullOrWhiteSpace(name))
        {
            errors["photo"] = ["Send a photo, a name or both."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        try
        {
            return TypedResults.Ok(await checks.CheckAsync(photo, name, cancellationToken));
        }
        catch (UnusablePhotoException exception)
        {
            return Unusable(exception);
        }
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem>> DecideAsync(
        Guid id, DecisionRequest request, IDuplicateCheckService checks, CancellationToken cancellationToken)
    {
        // Matched by name, so that numbers are not accepted.
        var name = Enum.GetNames<CheckDecision>()
            .FirstOrDefault(n => n.Equals(request.Decision?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (name is null)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["decision"] = [$"One of {string.Join(", ", Enum.GetNames<CheckDecision>())}."],
            });
        }

        return await checks.DecideAsync(id, Enum.Parse<CheckDecision>(name), request.ItemId, cancellationToken) switch
        {
            DecisionOutcome.Saved => TypedResults.NoContent(),
            DecisionOutcome.CheckNotFound => TypedResults.NotFound(),
            _ => TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["itemId"] = ["There is no such item."] }),
        };
    }

    private static async Task<Results<Ok<SearchResult>, ValidationProblem>> SearchAsync(
        [FromForm] PhotoForm? form, IDuplicateCheckService checks, CancellationToken cancellationToken)
    {
        var (photo, errors) = await ReadPhotoAsync(form?.Photo, form?.Corners, cancellationToken);
        if (photo is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        try
        {
            return TypedResults.Ok(new SearchResult(await checks.SearchByPhotoAsync(photo, cancellationToken)));
        }
        catch (UnusablePhotoException exception)
        {
            return Unusable(exception);
        }
    }

    private static async Task<(NewPhoto? Photo, Dictionary<string, string[]> Errors)> ReadPhotoAsync(
        IFormFile? file, string? corners, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return (null, new Dictionary<string, string[]> { ["photo"] = ["A photo is required."] });
        }

        var errors = CatalogValidation.CheckPhoto(
            await Uploads.ReadAsync(file, cancellationToken), null, corners, out var photo);
        return (photo, errors);
    }

    private static ValidationProblem Unusable(UnusablePhotoException exception) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["photo"] = [exception.Message] });
}
