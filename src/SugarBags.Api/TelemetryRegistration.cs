using Azure.Monitor.OpenTelemetry.AspNetCore;
using OpenTelemetry.Instrumentation.AspNetCore;

namespace SugarBags.Api;

public static class TelemetryRegistration
{
    /// <summary>
    /// Sends requests, calls to other services, logs and metrics to Application Insights. Without
    /// a connection string, as in local development, nothing is sent.
    /// </summary>
    public static IServiceCollection AddTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
        {
            return services;
        }

        // Everything is kept: with one user there is too little traffic to need sampling.
        services.AddOpenTelemetry().UseAzureMonitor(options =>
        {
            options.SamplingRatio = 1.0F;
            options.TracesPerSecond = null;
        });
        // The health probes arrive every few seconds and would bury the real requests.
        services.Configure<AspNetCoreTraceInstrumentationOptions>(
            options => options.Filter = context => !context.Request.Path.StartsWithSegments("/health"));
        return services;
    }
}
