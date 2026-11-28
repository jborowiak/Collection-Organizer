using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using SugarBags.UI;
using SugarBags.UI.Api;
using SugarBags.UI.Camera;
using SugarBags.Web;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<Routes>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// "Api:BaseUrl" (wwwroot/appsettings*.json) names the API; empty means the web app's own origin.
var apiBase = builder.Configuration["Api:BaseUrl"];
var apiAddress = new Uri(string.IsNullOrWhiteSpace(apiBase)
    ? builder.HostEnvironment.BaseAddress
    : apiBase.TrimEnd('/') + "/");
builder.Services.AddScoped(_ => new SugarBagsApiClient(new HttpClient { BaseAddress = apiAddress }));
builder.Services.AddScoped<ICameraService, BrowserCameraService>();

await builder.Build().RunAsync();
