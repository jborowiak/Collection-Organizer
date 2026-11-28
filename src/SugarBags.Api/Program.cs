using System.Globalization;
using System.Text.Json.Serialization;
using SugarBags.Api;
using SugarBags.Application.Indexing;
using SugarBags.Infrastructure;
using SugarBags.Infrastructure.Catalog;
using SugarBags.Worker;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.IsDevelopment());
builder.Services.AddVision(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddPhotoIndexing(
    builder.Configuration.GetSection("Indexing").Get<IndexingOptions>() ?? new IndexingOptions());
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

await app.Services.InitializeInfrastructureAsync();

// "dotnet run --project src/SugarBags.Api -- seed [count]": add synthetic items and stop.
if (args is ["seed", ..])
{
    var count = 10_000;
    if (!app.Environment.IsDevelopment()
        || (args.Length > 1 && (!int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out count) || count < 1)))
    {
        Console.Error.WriteLine("Usage (development only): seed [number of items]");
        return 1;
    }

    await SyntheticItems.AddAsync(app.Services, count);
    Console.WriteLine($"Added {count} synthetic items, tagged \"{SyntheticItems.Tag}\".");
    return 0;
}

// "dotnet run --project src/SugarBags.Api -- reindex": queue every photo again, for example after
// the model changed. The running API does the work.
if (args is ["reindex"])
{
    await using var scope = app.Services.CreateAsyncScope();
    var queued = await Reindexing.QueueAllAsync(
        scope.ServiceProvider.GetRequiredService<IPhotoIndexStore>(),
        scope.ServiceProvider.GetRequiredService<IIndexQueue>());
    Console.WriteLine($"Queued {queued} photos for indexing.");
    return 0;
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
app.MapCatalog();

app.Run();
return 0;
