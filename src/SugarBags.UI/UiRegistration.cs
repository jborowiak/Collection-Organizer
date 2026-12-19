using Microsoft.Extensions.DependencyInjection;
using SugarBags.UI.Api;
using SugarBags.UI.Collection;

namespace SugarBags.UI;

public static class UiRegistration
{
    /// <summary>
    /// The services the pages need, except the platform's own: <see cref="Camera.ICameraService"/>,
    /// <see cref="Identity.IAccountActions"/> and Blazor's authentication state.
    /// </summary>
    /// <param name="apiAddress">Where the API is, ending in "/".</param>
    /// <param name="apiHandler">
    /// Sends the API requests, e.g. adding the signed-in user's access token; null to send them as
    /// they are.
    /// </param>
    public static IServiceCollection AddSugarBagsUi(
        this IServiceCollection services,
        Uri apiAddress,
        Func<IServiceProvider, HttpMessageHandler>? apiHandler = null)
    {
        services.AddScoped(provider =>
        {
            var http = apiHandler is null ? new HttpClient() : new HttpClient(apiHandler(provider));
            http.BaseAddress = apiAddress;
            return new SugarBagsApiClient(http);
        });
        services.AddScoped<CollectionBrowseState>();
        services.AddScoped<Camera.PhotoUrls>();
        services.AddScoped<Camera.PhotoPreviews>();
        return services;
    }
}
