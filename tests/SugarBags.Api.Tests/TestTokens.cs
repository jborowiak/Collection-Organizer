using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace SugarBags.Api.Tests;

/// <summary>
/// Access tokens shaped like those of the Entra tenant, signed with a key made for the test run.
/// The API checks them as it checks real ones; only where it gets the signing key and the expected
/// issuer from differs.
/// </summary>
public static class TestTokens
{
    private static readonly RsaSecurityKey Key = new(RSA.Create(2048)) { KeyId = "test-key" };

    public const string TenantId = "11111111-1111-1111-1111-111111111111";

    public const string ApiClientId = "22222222-2222-2222-2222-222222222222";

    public const string Issuer = $"https://{TenantId}.ciamlogin.com/{TenantId}/v2.0";

    public static IReadOnlyDictionary<string, string> Settings { get; } = new Dictionary<string, string>
    {
        ["Auth:UseDevelopmentUser"] = "false",
        ["AzureAd:Instance"] = "https://test.ciamlogin.com/",
        ["AzureAd:TenantId"] = TenantId,
        ["AzureAd:ClientId"] = ApiClientId,
    };

    public static string Create(
        string accountId,
        string? scope = Authentication.Scope,
        string audience = ApiClientId,
        string issuer = Issuer,
        TimeSpan? lifetime = null,
        SecurityKey? key = null,
        string? name = "Test collector")
    {
        var claims = new Dictionary<string, object>
        {
            ["oid"] = accountId,
            ["tid"] = TenantId,
            ["ver"] = "2.0",
            ["sub"] = "s-" + accountId,
        };
        if (scope is not null)
        {
            claims["scp"] = scope;
        }

        if (name is not null)
        {
            claims["name"] = name;
        }

        var expires = DateTime.UtcNow + (lifetime ?? TimeSpan.FromHours(1));
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Claims = claims,
            NotBefore = expires - TimeSpan.FromHours(2),
            IssuedAt = expires - TimeSpan.FromHours(2),
            Expires = expires,
            SigningCredentials = new SigningCredentials(key ?? Key, SecurityAlgorithms.RsaSha256),
        });
    }

    /// <summary>Makes the API take the signing key and issuer from here instead of the internet.</summary>
    public static void Trust(JwtBearerOptions options)
    {
        var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
        configuration.SigningKeys.Add(Key);
        options.Configuration = configuration;
        options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
        options.TokenValidationParameters.IssuerValidator = null;
        options.TokenValidationParameters.ValidateIssuer = true;
        options.TokenValidationParameters.ValidIssuer = Issuer;
        options.TokenValidationParameters.IssuerSigningKeyValidator = null;
    }
}
