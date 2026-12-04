using System.Text.Json.Serialization;
using SugarBags.Api;
using SugarBags.Application.DuplicateDetection;
using SugarBags.Infrastructure;
using SugarBags.Worker;

var builder = WebApplication.CreateBuilder(args);
// Development commands have nobody to sign in; they work on the local development user.
var developmentUser = Authentication.UsesDevelopmentUser(builder.Configuration, builder.Environment)
    || (builder.Environment.IsDevelopment() && DevelopmentCommands.IsCommand(args));
builder.Services.AddInfrastructure(builder.Configuration, developmentUser);
builder.Services.AddTelemetry(builder.Configuration);
if (!developmentUser)
{
    builder.Services.AddSignIn(builder.Configuration);
}

builder.Services.AddVision(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddPhotoIndexing(
    builder.Configuration.GetSection("Indexing").Get<IndexingOptions>() ?? new IndexingOptions());
// Weights and thresholds can be overridden in the "DuplicateDetection" section.
builder.Services.AddSingleton(
    builder.Configuration.GetSection("DuplicateDetection").Get<DuplicateDetectionOptions>()
    ?? new DuplicateDetectionOptions());
builder.Services.AddScoped<DuplicateDetectionPipeline>();
builder.Services.AddWebClientCors(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(
    options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

// Errors are answered as ProblemDetails, also in development. A request that cannot be read is
// the client's fault: in development it arrives here as an exception that knows its status code.
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException bad
        ? bad.StatusCode
        : StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages();
app.UseCors();
if (!developmentUser)
{
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseSignedInUser();
}

await app.Services.InitializeInfrastructureAsync();

// "-- seed", "-- import <folder>" or "-- reindex": do that and stop.
if (await DevelopmentCommands.RunAsync(args, app) is { } exitCode)
{
    return exitCode;
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Sugar Bags API");
        options.RoutePrefix = "swagger";
    });
    app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
}

// Says only that the process answers. It deliberately leaves the database alone: a health probe
// would otherwise keep it awake and use up the free tier's compute hours.
app.MapGet("/health", () => Results.Ok(new { status = "healthy" })).WithTags("Health");
// Everything with data needs a signed-in user; only the health check above is open.
var api = app.MapGroup("");
if (!developmentUser)
{
    api.RequireAuthorization(Authentication.Scope);
}

api.MapCatalog();
api.MapPeople();
api.MapDuplicateChecks();

app.Run();
return 0;
