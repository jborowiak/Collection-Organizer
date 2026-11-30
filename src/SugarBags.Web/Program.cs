using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;
using SugarBags.UI;
using SugarBags.UI.Camera;
using SugarBags.UI.Identity;
using SugarBags.Web;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add(typeof(Routes), "#app", ParameterView.FromDictionary(new Dictionary<string, object?>
{
    // The sign-in callback pages live here, not in the shared UI.
    [nameof(Routes.AdditionalAssemblies)] = new[] { typeof(BrowserAccountActions).Assembly },
}));
builder.RootComponents.Add<HeadOutlet>("head::after");

// "Api:BaseUrl" (wwwroot/appsettings*.json) names the API; empty means the web app's own origin.
var apiBase = builder.Configuration["Api:BaseUrl"];
var apiAddress = new Uri(string.IsNullOrWhiteSpace(apiBase)
    ? builder.HostEnvironment.BaseAddress
    : apiBase.TrimEnd('/') + "/");

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<ICameraService, BrowserCameraService>();

// The development switch goes with the API's "Auth:UseDevelopmentUser".
if (builder.HostEnvironment.IsDevelopment() && builder.Configuration.GetValue<bool>("Auth:UseDevelopmentUser"))
{
    builder.Services.AddAuthorizationCore();
    builder.Services.AddScoped<DevelopmentSignIn>();
    builder.Services.AddScoped<AuthenticationStateProvider>(p => p.GetRequiredService<DevelopmentSignIn>());
    builder.Services.AddScoped<IAccountActions>(p => p.GetRequiredService<DevelopmentSignIn>());
    builder.Services.AddSugarBagsUi(apiAddress);
}
else
{
    var scope = builder.Configuration["AzureAd:ApiScope"]
        ?? throw new InvalidOperationException("AzureAd:ApiScope is not configured.");
    builder.Services.AddMsalAuthentication(options =>
    {
        builder.Configuration.Bind("AzureAd", options.ProviderOptions.Authentication);
        options.ProviderOptions.DefaultAccessTokenScopes.Add(scope);
        // A redirect, not a popup: popups are unreliable in an installed app on a phone.
        options.ProviderOptions.LoginMode = "redirect";
        // Not the default session storage: the sign-in stays when the tab is closed.
        options.ProviderOptions.Cache.CacheLocation = "localStorage";
    });
    var domainHint = builder.Configuration["AzureAd:DomainHint"];
    builder.Services.AddScoped(
        p => new BrowserAccountActions(
            p.GetRequiredService<NavigationManager>(),
            (IJSInProcessRuntime)p.GetRequiredService<IJSRuntime>(),
            domainHint));
    builder.Services.AddScoped<IAccountActions>(p => p.GetRequiredService<BrowserAccountActions>());
    builder.Services.AddSugarBagsUi(apiAddress, p => new ApiTokenHandler(
        p.GetRequiredService<IAccessTokenProvider>(),
        p.GetRequiredService<NavigationManager>(),
        p.GetRequiredService<BrowserAccountActions>(),
        apiAddress,
        scope));
}

await builder.Build().RunAsync();
