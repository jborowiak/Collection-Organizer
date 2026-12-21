using Microsoft.AspNetCore.Http.HttpResults;
using SugarBags.Application;

namespace SugarBags.Api;

/// <summary>
/// Error answers with messages for the user (architecture §7): the English text where
/// ProblemDetails puts it, and its code and values for the client to translate. Validation errors
/// get <c>codes</c> next to <c>errors</c> (per field, a <c>{ code, values }</c> for each message);
/// other errors get <c>code</c> and <c>values</c> next to <c>detail</c>.
/// </summary>
public static class Problems
{
    public static ValidationProblem Validation(IReadOnlyDictionary<string, UserMessage[]> errors) =>
        TypedResults.ValidationProblem(
            errors.ToDictionary(e => e.Key, e => e.Value.Select(m => m.Text).ToArray()),
            extensions: new Dictionary<string, object?>
            {
                ["codes"] = errors.ToDictionary(e => e.Key, e => e.Value.Select(Coded).ToArray()),
            });

    public static ValidationProblem Validation(string field, UserMessage message) =>
        Validation(new Dictionary<string, UserMessage[]> { [field] = [message] });

    public static ProblemHttpResult Conflict(UserMessage message) =>
        TypedResults.Problem(
            message.Text,
            statusCode: StatusCodes.Status409Conflict,
            extensions: new Dictionary<string, object?> { ["code"] = message.Code, ["values"] = message.Values });

    private static object Coded(UserMessage message) => new { code = message.Code, values = message.Values };
}
