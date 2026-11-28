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
        GetAsync<CollectionStats>("api/stats", cancellationToken);

    private async Task<T> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(path, cancellationToken);
        }
        catch (HttpRequestException e)
        {
            // In a browser this is all one learns about a server that is down, a missing network
            // or a refused cross-origin request.
            throw new ApiException("The server cannot be reached. Check your connection and try again.", inner: e);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new ApiException(await ProblemTitleAsync(response, cancellationToken), response.StatusCode);
            }

            return await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken)
                ?? throw new ApiException("The server sent an empty answer.", response.StatusCode);
        }
    }

    /// <summary>The title of a ProblemDetails answer, or a general message.</summary>
    private static async Task<string> ProblemTitleAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<Problem>(Json, cancellationToken);
            if (!string.IsNullOrWhiteSpace(problem?.Detail))
            {
                return problem.Detail;
            }

            if (!string.IsNullOrWhiteSpace(problem?.Title))
            {
                return problem.Title;
            }
        }
        catch (JsonException)
        {
            // Not a ProblemDetails answer.
        }
        catch (NotSupportedException)
        {
            // Not JSON at all.
        }

        return $"The server answered with an error ({(int)response.StatusCode}). Please try again.";
    }

    private sealed record Problem(string? Title, string? Detail);
}
