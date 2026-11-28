using System.Net;

namespace SugarBags.UI.Api;

/// <summary>The API could not be reached or refused the request. The message can be shown to the user.</summary>
public sealed class ApiException(string message, HttpStatusCode? status = null, Exception? inner = null)
    : Exception(message, inner)
{
    /// <summary>Null when no answer came at all.</summary>
    public HttpStatusCode? Status { get; } = status;
}
