using Microsoft.Extensions.DependencyInjection;
using SugarBags.UI.Api;
using SugarBags.UI.Collection;

namespace SugarBags.UI;

public static class UiRegistration
{
    /// <summary>The services the pages need, except the platform's own (<see cref="Camera.ICameraService"/>).</summary>
    /// <param name="apiAddress">Where the API is, ending in "/".</param>
    public static IServiceCollection AddSugarBagsUi(this IServiceCollection services, Uri apiAddress)
    {
        services.AddScoped(_ => new SugarBagsApiClient(new HttpClient { BaseAddress = apiAddress }));
        services.AddScoped<CollectionBrowseState>();
        services.AddScoped<Camera.PhotoUrls>();
        return services;
    }
}
