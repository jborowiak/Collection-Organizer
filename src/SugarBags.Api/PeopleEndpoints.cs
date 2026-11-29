using Microsoft.AspNetCore.Http.HttpResults;
using SugarBags.Application.Catalog;

namespace SugarBags.Api;

/// <param name="Name">The person's new name.</param>
public sealed record PersonRequest(string? Name);

/// <summary>The people of the "From" field (architecture §7).</summary>
public static class PeopleEndpoints
{
    public static IEndpointRouteBuilder MapPeople(this IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/people").WithTags("People");

        api.MapGet("", async (IPeopleService people, CancellationToken cancellationToken) =>
            TypedResults.Ok(await people.ListAsync(cancellationToken)));
        api.MapPut("/{id:guid}", RenameAsync);
        api.MapDelete("/{id:guid}", DeleteAsync);

        return routes;
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem, ProblemHttpResult>> RenameAsync(
        Guid id, PersonRequest request, IPeopleService people, CancellationToken cancellationToken)
    {
        var errors = CatalogValidation.CheckPersonName(request.Name);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return await people.RenameAsync(id, request.Name!, cancellationToken) switch
        {
            PersonOutcome.Done => TypedResults.NoContent(),
            PersonOutcome.NotFound => TypedResults.NotFound(),
            _ => Conflict("Another person already has this name."),
        };
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DeleteAsync(
        Guid id, IPeopleService people, CancellationToken cancellationToken) =>
        await people.DeleteAsync(id, cancellationToken) switch
        {
            PersonOutcome.Done => TypedResults.NoContent(),
            PersonOutcome.NotFound => TypedResults.NotFound(),
            _ => Conflict("This person cannot be removed while items are connected to them."),
        };

    private static ProblemHttpResult Conflict(string detail) =>
        TypedResults.Problem(detail, statusCode: StatusCodes.Status409Conflict);
}
