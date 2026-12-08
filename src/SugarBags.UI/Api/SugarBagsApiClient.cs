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

        if (!string.IsNullOrEmpty(query.Country))
        {
            parameters.Add("country=" + Uri.EscapeDataString(query.Country));
        }

        if (query.WithoutPhotoOnly)
        {
            parameters.Add("hasPhoto=false");
        }

        return ReadAsync<ItemPage>(HttpMethod.Get, "api/items?" + string.Join('&', parameters), null, cancellationToken);
    }

    /// <returns>The countries of the items with their counts; the items without a country are last.</returns>
    public Task<IReadOnlyList<CountryCount>> ListCountriesAsync(CancellationToken cancellationToken = default) =>
        ReadAsync<IReadOnlyList<CountryCount>>(HttpMethod.Get, "api/countries", null, cancellationToken);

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

    /// <summary>Suggests the bag's corners for the crop tool.</summary>
    public Task<DetectedCorners> DetectCornersAsync(PhotoUpload photo, CancellationToken cancellationToken = default)
    {
        var form = new MultipartFormDataContent();
        AddPhoto(form, photo with { Corners = null });
        return ReadAsync<DetectedCorners>(HttpMethod.Post, "api/images/detect-corners", form, cancellationToken);
    }

    /// <summary>"Check if I already have it" with a photo, a name or both.</summary>
    /// <exception cref="ApiException">With <see cref="ApiException.Errors"/> when the photo or name cannot be used.</exception>
    public Task<CheckResult> CheckAsync(PhotoUpload? photo, string? name, CancellationToken cancellationToken = default)
    {
        var form = new MultipartFormDataContent();
        if (photo is not null)
        {
            AddPhoto(form, photo);
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            form.Add(new StringContent(name.Trim()), "name");
        }

        return ReadAsync<CheckResult>(HttpMethod.Post, "api/duplicate-checks", form, cancellationToken);
    }

    /// <param name="itemId">For a duplicate, the existing item, when the user picked one.</param>
    public Task DecideAsync(Guid checkId, CheckDecision decision, Guid? itemId = null, CancellationToken cancellationToken = default) =>
        SendAsync(
            HttpMethod.Post,
            $"api/duplicate-checks/{checkId}/decision",
            JsonContent.Create(new { decision = decision.ToString(), itemId }, options: Json),
            cancellationToken);

    /// <summary>Saves a new item, with the photo of a check, a new photo or none.</summary>
    /// <param name="checkId">A check whose photo becomes the item's first photo; not together with <paramref name="photo"/>.</param>
    public Task<ItemDetails> CreateItemAsync(
        ItemInput input, PhotoUpload? photo = null, Guid? checkId = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var form = new MultipartFormDataContent();
        void Field(string name, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                form.Add(new StringContent(value), name);
            }
        }

        Field("name", input.Name);
        Field("description", input.Description);
        Field("countryCode", input.CountryCode);
        Field("city", input.City);
        Field("yearAcquired", input.YearAcquired?.ToString(CultureInfo.InvariantCulture));
        Field("tags", input.Tags);
        Field("from", input.From);
        Field("checkId", checkId?.ToString());
        if (photo is not null)
        {
            AddPhoto(form, photo);
        }

        return ReadAsync<ItemDetails>(HttpMethod.Post, "api/items", form, cancellationToken);
    }

    /// <returns>The item with all its photos.</returns>
    public Task<ItemDetails> AddPhotoAsync(
        Guid itemId, PhotoUpload photo, PhotoSide? side, CancellationToken cancellationToken = default)
    {
        var form = new MultipartFormDataContent();
        AddPhoto(form, photo);
        if (side is not null)
        {
            form.Add(new StringContent(side.ToString()!), "side");
        }

        return ReadAsync<ItemDetails>(HttpMethod.Post, $"api/items/{itemId}/photos", form, cancellationToken);
    }

    public Task<IReadOnlyList<PersonSummary>> ListPeopleAsync(CancellationToken cancellationToken = default) =>
        ReadAsync<IReadOnlyList<PersonSummary>>(HttpMethod.Get, "api/people", null, cancellationToken);

    /// <exception cref="ApiException">When the name cannot be used, e.g. another person has it.</exception>
    public Task RenamePersonAsync(Guid id, string name, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Put, $"api/people/{id}", JsonContent.Create(new { name }, options: Json), cancellationToken);

    /// <exception cref="ApiException">When items are connected to the person.</exception>
    public Task DeletePersonAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Delete, $"api/people/{id}", null, cancellationToken);

    private static void AddPhoto(MultipartFormDataContent form, PhotoUpload photo)
    {
        var content = new ByteArrayContent(photo.Content);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(photo.ContentType);
        var extension = photo.ContentType switch
        {
            "image/png" => ".png",
            "image/webp" => ".webp",
            _ => ".jpg",
        };
        form.Add(content, "photo", "photo" + extension);
        if (photo.Corners is { Count: 8 } corners)
        {
            form.Add(
                new StringContent(string.Join(',', corners.Select(c => c.ToString("0.#####", CultureInfo.InvariantCulture)))),
                "corners");
        }
    }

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
            HttpStatusCode.Unauthorized => "Your sign-in was not accepted. Sign out and sign in again.",
            // The id lets the owner add the account to the API's list.
            HttpStatusCode.Forbidden when !string.IsNullOrWhiteSpace(problem?.AccountId) =>
                $"This account is not allowed to use this app. Account ID: {problem.AccountId}",
            HttpStatusCode.NotFound => "This no longer exists. Please reload the page.",
            _ when problem?.Errors is { Count: > 0 } => "Please correct the marked fields.",
            _ when !string.IsNullOrWhiteSpace(problem?.Detail) => problem.Detail,
            _ => $"The server answered with an error ({(int)response.StatusCode}). Please try again.",
        };
        return new ApiException(message, response.StatusCode, problem?.Errors);
    }

    private sealed record Problem(string? Title, string? Detail, Dictionary<string, string[]>? Errors, string? AccountId);
}
