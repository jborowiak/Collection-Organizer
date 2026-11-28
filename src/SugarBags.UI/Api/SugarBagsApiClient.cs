using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SugarBags.UI.Api;

/// <summary>Typed access to the Sugar Bags API. Failures arrive as <see cref="ApiException"/>.</summary>
public sealed class SugarBagsApiClient(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public Task<CollectionStats> GetStatsAsync(CancellationToken cancellationToken = default) =>
        ReadAsync<CollectionStats>(HttpMethod.Get, "api/stats", null, cancellationToken);

    public Task<ItemPage> ListItemsAsync(ItemQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var parameters = new List<string>
        {
            "sort=" + query.Sort.ToString().ToLowerInvariant(),
            "page=" + query.Page.ToString(CultureInfo.InvariantCulture),
            "pageSize=" + query.PageSize.ToString(CultureInfo.InvariantCulture),
        };
        if (!string.IsNullOrWhiteSpace(query.Name))
        {
            parameters.Add("name=" + Uri.EscapeDataString(query.Name.Trim()));
        }

        if (query.WithoutPhotoOnly)
        {
            parameters.Add("hasPhoto=false");
        }

        return ReadAsync<ItemPage>(HttpMethod.Get, "api/items?" + string.Join('&', parameters), null, cancellationToken);
    }

    /// <returns>Null when the item does not exist (any more).</returns>
    public async Task<ItemDetails?> GetItemAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            return await ReadAsync<ItemDetails>(HttpMethod.Get, $"api/items/{id}", null, cancellationToken);
        }
        catch (ApiException e) when (e.Status == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <exception cref="ApiException">With <see cref="ApiException.Errors"/> when the input is not valid.</exception>
    public Task<ItemDetails> UpdateItemAsync(Guid id, ItemInput input, CancellationToken cancellationToken = default) =>
        ReadAsync<ItemDetails>(HttpMethod.Put, $"api/items/{id}", JsonContent.Create(input, options: Json), cancellationToken);

    public Task DeleteItemAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Delete, $"api/items/{id}", null, cancellationToken);

    public Task DeletePhotoAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Delete, $"api/photos/{id}", null, cancellationToken);

    private async Task<T> ReadAsync<T>(HttpMethod method, string path, HttpContent? content, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(method, path, content, cancellationToken);
        return await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken)
            ?? throw new ApiException("The server sent an empty answer.", response.StatusCode);
    }

    /// <returns>A successful answer, which the caller disposes.</returns>
    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, HttpContent? content, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            using var request = new HttpRequestMessage(method, path) { Content = content };
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException e)
        {
            // In a browser this is all one learns about a server that is down, a missing network
            // or a refused cross-origin request.
            throw new ApiException("The server cannot be reached. Check your connection and try again.", inner: e);
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            throw await ProblemAsync(response, cancellationToken);
        }
    }

    /// <summary>Turns a ProblemDetails answer into an exception with a message for the user.</summary>
    private static async Task<ApiException> ProblemAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        Problem? problem = null;
        try
        {
            problem = await response.Content.ReadFromJsonAsync<Problem>(Json, cancellationToken);
        }
        catch (JsonException)
        {
            // Not a ProblemDetails answer.
        }
        catch (NotSupportedException)
        {
            // Not JSON at all.
        }

        var message = response.StatusCode switch
        {
            HttpStatusCode.NotFound => "This item no longer exists.",
            _ when problem?.Errors is { Count: > 0 } => "Please correct the marked fields.",
            _ when !string.IsNullOrWhiteSpace(problem?.Detail) => problem.Detail,
            _ => $"The server answered with an error ({(int)response.StatusCode}). Please try again.",
        };
        return new ApiException(message, response.StatusCode, problem?.Errors);
    }

    private sealed record Problem(string? Title, string? Detail, Dictionary<string, string[]>? Errors);
}
