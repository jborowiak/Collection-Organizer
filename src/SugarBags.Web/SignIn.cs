using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using SugarBags.UI.Identity;

namespace SugarBags.Web;

/// <summary>Sign-in in the browser with MSAL, against the Entra external tenant.</summary>
/// <param name="domainHint">
/// Sends the user straight to this identity provider, e.g. "Google"; null to let the tenant ask.
/// </param>
public sealed class BrowserAccountActions(NavigationManager navigation, string? domainHint) : IAccountActions
{
    public void SignIn()
    {
        var request = new InteractiveRequestOptions
        {
            Interaction = InteractionType.SignIn,
            ReturnUrl = navigation.Uri,
        };
        if (!string.IsNullOrWhiteSpace(domainHint))
        {
            // The name of MSAL's login request property, which becomes "domain_hint" in the address.
            request.TryAddAdditionalParameter("domainHint", domainHint);
        }

        navigation.NavigateToLogin("authentication/login", request);
    }

    public void SignOut() => navigation.NavigateToLogout("authentication/logout");
}

/// <summary>
/// Adds the access token to API requests. When there is none to be had without the user (the
/// sign-in has expired), it sends the user to sign in.
/// </summary>
public sealed class ApiTokenHandler : DelegatingHandler
{
    public ApiTokenHandler(IAccessTokenProvider tokens, NavigationManager navigation, Uri apiAddress, string scope)
    {
        // The token goes to the API only, never to other addresses.
        InnerHandler = new AuthorizationMessageHandler(tokens, navigation)
        {
            InnerHandler = new HttpClientHandler(),
        }.ConfigureHandler([apiAddress.ToString()], [scope]);
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await base.SendAsync(request, cancellationToken);
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        }
    }
}

/// <summary>
/// No sign-in: matches the API's development switch, which runs everything as one local user.
/// </summary>
public sealed class DevelopmentSignIn : AuthenticationStateProvider, IAccountActions
{
    private static readonly Task<AuthenticationState> SignedIn = Task.FromResult(new AuthenticationState(
        new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Development user")], "development"))));

    public override Task<AuthenticationState> GetAuthenticationStateAsync() => SignedIn;

    public void SignIn()
    {
    }

    public void SignOut()
    {
    }
}
