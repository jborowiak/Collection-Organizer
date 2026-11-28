namespace SugarBags.Api;

public static class CorsRegistration
{
    /// <summary>Configuration key of the list of web app origins, e.g. "https://localhost:7100".</summary>
    public const string OriginsKey = "Cors:AllowedOrigins";

    /// <summary>
    /// Lets the web app, which is served from another origin, call the API. Only the configured
    /// origins are allowed; with none configured, browsers on other origins are refused.
    /// </summary>
    public static IServiceCollection AddWebClientCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection(OriginsKey).GetChildren()
            .Select(c => c.Value?.Trim().TrimEnd('/'))
            .Where(o => !string.IsNullOrEmpty(o))
            .Cast<string>()
            .ToArray();

        services.AddCors(options => options.AddDefaultPolicy(policy =>
        {
            policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
            // Lets the browser cache the answer to the preflight request for ten minutes.
            policy.SetPreflightMaxAge(TimeSpan.FromMinutes(10));
        }));
        return services;
    }
}
