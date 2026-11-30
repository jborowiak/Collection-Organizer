namespace SugarBags.UI.Identity;

/// <summary>
/// Signing in and out (architecture §3). Each host does it its own way: the web app with MSAL in
/// the browser, a native app (phase 2) with its platform's sign-in. Who is signed in comes from
/// Blazor's <c>AuthenticationStateProvider</c>, which the host registers too.
/// </summary>
public interface IAccountActions
{
    /// <summary>Starts signing in and returns to the current page afterwards.</summary>
    void SignIn();

    /// <summary>
    /// Starts signing in without being asked to, for a user the identity provider may still
    /// remember. A host does not do it after a sign-out, nor again and again if it does not work.
    /// </summary>
    /// <returns>True when signing in started.</returns>
    bool TrySignInAutomatically();

    void SignOut();
}
