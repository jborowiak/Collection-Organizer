using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;
using SugarBags.Application.Identity;
using SugarBags.Infrastructure.Identity;

namespace SugarBags.Api;

/// <summary>Which accounts may use the app. Everyone else is refused, even with a valid sign-in.</summary>
public interface IAllowedAccounts
{
    /// <param name="accountId">The token's <c>oid</c>.</param>
    bool Contains(string accountId);
}

/// <summary>
/// The ids listed in <c>Auth:AllowedAccountIds</c>. With none listed, nobody is allowed.
/// </summary>
public sealed class ConfiguredAccounts(IConfiguration configuration) : IAllowedAccounts
{
    public const string Key = "Auth:AllowedAccountIds";

    private readonly HashSet<string> _ids = configuration.GetSection(Key).GetChildren()
        .Select(c => c.Value?.Trim())
        .Where(id => !string.IsNullOrEmpty(id))
        .Cast<string>()
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public bool Contains(string accountId) => _ids.Contains(accountId);
}

/// <summary>
/// Sign-in (architecture §3): the API accepts access tokens of the Entra external tenant that were
/// issued for it, lets in only the allowed accounts and runs the request as that user.
/// </summary>
public static class Authentication
{
    /// <summary>The permission the web app asks for.</summary>
    public const string Scope = "access_as_user";

    public const string DevelopmentUserKey = "Auth:UseDevelopmentUser";

    /// <summary>
    /// Whether to run without sign-in, as one fixed local user. Off unless switched on, and refused
    /// outside development, so that a forgotten setting cannot open the deployed app.
    /// </summary>
    public static bool UsesDevelopmentUser(IConfiguration configuration, IHostEnvironment environment)
    {
        if (!configuration.GetValue<bool>(DevelopmentUserKey))
        {
            return false;
        }

        return environment.IsDevelopment()
            ? true
            : throw new InvalidOperationException($"{DevelopmentUserKey} is only allowed in development.");
    }

    public static IServiceCollection AddSignIn(this IServiceCollection services, IConfiguration configuration)
    {
        foreach (var key in new[] { "AzureAd:Instance", "AzureAd:TenantId", "AzureAd:ClientId" })
        {
            if (string.IsNullOrWhiteSpace(configuration[key]))
            {
                throw new InvalidOperationException($"{key} is not configured.");
            }
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddMicrosoftIdentityWebApi(configuration.GetSection("AzureAd"));
        services.AddAuthorizationBuilder()
            .AddPolicy(Scope, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(context => context.User
                    .FindAll(c => c.Type is "scp" or ClaimConstants.Scope)
                    .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    .Contains(Scope)));
        services.AddSingleton<IAllowedAccounts, ConfiguredAccounts>();
        return services;
    }

    /// <summary>
    /// After authorization: refuses accounts that are not allowed, creates the user on the first
    /// sign-in and makes it the request's current user.
    /// </summary>
    public static IApplicationBuilder UseSignedInUser(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        // Anonymous endpoints (health) have no user.
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await next();
            return;
        }

        // "oid" never changes; the e-mail address may.
        var accountId = context.User.GetObjectId();
        var allowed = context.RequestServices.GetRequiredService<IAllowedAccounts>();
        if (string.IsNullOrEmpty(accountId) || !allowed.Contains(accountId))
        {
            // The caller's own id, so that the owner can add it to the list.
            await Results.Problem(
                    title: "This account is not allowed to use this app.",
                    statusCode: StatusCodes.Status403Forbidden,
                    extensions: new Dictionary<string, object?> { ["accountId"] = accountId })
                .ExecuteAsync(context);
            return;
        }

        var accounts = context.RequestServices.GetRequiredService<IUserAccounts>();
        var userId = await accounts.GetOrCreateAsync(
            accountId, context.User.FindFirst("name")?.Value, context.RequestAborted);
        context.RequestServices.GetRequiredService<SignedInUser>().SignIn(userId);
        await next();
    });
}
