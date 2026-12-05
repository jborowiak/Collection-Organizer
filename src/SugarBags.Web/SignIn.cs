using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.JSInterop;
using SugarBags.UI.Identity;

namespace SugarBags.Web;

/// <summary>Sign-in in the browser with MSAL, against the Entra external tenant.</summary>
/// <param name="domainHint">
/// Sends the user straight to this identity provider, e.g. "Google"; null to let the tenant ask.
/// </param>
public sealed class BrowserAccountActions(
    NavigationManager navigation, IJSInProcessRuntime js, string? domainHint) : IAccountActions
{
    /// <summary>In localStorage, so every tab knows, also after the browser was closed.</summary>
    private const string SignedOutKey = "sugarbags.signedOut";

    /// <summary>In sessionStorage, which lasts as long as the tab, also across the redirects.</summary>
    private const string TriedKey = "sugarbags.autoSignInTried";

    public bool TrySignInAutomatically()
    {
        // Once per tab: after a sign-in that failed or was left with "back", the user decides.
        if (js.Invoke<string?>("localStorage.getItem", SignedOutKey) is not null
            || js.Invoke<string?>("sessionStorage.getItem", TriedKey) is not null)
        {
            return false;
        }

        js.InvokeVoid("sessionStorage.setItem", TriedKey, "true");
        NavigateToSignIn();
        return true;
    }

    public void SignIn()
    {
        js.InvokeVoid("localStorage.removeItem", SignedOutKey);
        NavigateToSignIn();
    }

    public void SignOut()
    {
        js.InvokeVoid("localStorage.setItem", SignedOutKey, "true");
        // Guests see the landing page again (js/boot.js).
        js.InvokeVoid("localStorage.removeItem", SignedInHint.StorageKey);
        navigation.NavigateToLogout("authentication/logout");
    }

    /// <summary>For a signed-in page that can no longer get an access token without the user.</summary>
    public void SignInAgain(AccessTokenNotAvailableException exception)
    {
        if (js.Invoke<string?>("localStorage.getItem", SignedOutKey) is not null)
        {
            // Signed out in another tab: show the sign-in page instead of signing in again.
            navigation.NavigateTo("", forceLoad: true);
            return;
        }

        exception.Redirect(AddDomainHint);
    }

    private void NavigateToSignIn()
    {
        var request = new InteractiveRequestOptions
        {
            Interaction = InteractionType.SignIn,
            ReturnUrl = navigation.Uri,
        };
        AddDomainHint(request);
        navigation.NavigateToLogin("authentication/login", request);
    }

    private void AddDomainHint(InteractiveRequestOptions request)
    {
        if (!string.IsNullOrWhiteSpace(domainHint))
        {
            // The name of MSAL's login request property, which becomes "domain_hint" in the address.
            request.TryAddAdditionalParameter("domainHint", domainHint);
        }
    }
}

/// <summary>
/// Adds the access token to API requests. When there is none to be had without the user (the
/// sign-in has expired), it sends the user to sign in.
/// </summary>
public sealed class ApiTokenHandler : DelegatingHandler
{
    private readonly BrowserAccountActions _account;

    public ApiTokenHandler(
        IAccessTokenProvider tokens, NavigationManager navigation, BrowserAccountActions account,
        Uri apiAddress, string scope)
    {
        _account = account;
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
            _account.SignInAgain(exception);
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

    public bool TrySignInAutomatically() => false;

    public void SignOut()
    {
    }
}
