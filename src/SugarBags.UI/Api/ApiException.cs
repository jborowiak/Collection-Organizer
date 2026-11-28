using System.Net;

namespace SugarBags.UI.Api;

/// <summary>The API could not be reached or refused the request. The message can be shown to the user.</summary>
public sealed class ApiException(
    string message,
    HttpStatusCode? status = null,
    IReadOnlyDictionary<string, string[]>? errors = null,
    Exception? inner = null)
    : Exception(message, inner)
{
    /// <summary>Null when no answer came at all.</summary>
    public HttpStatusCode? Status { get; } = status;

    /// <summary>Validation errors per field, named as in the API (e.g. "name"); empty otherwise.</summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; } =
        errors ?? new Dictionary<string, string[]>();
}
