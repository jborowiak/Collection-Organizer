using SugarBags.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.IsDevelopment());

var app = builder.Build();

await app.Services.InitializeInfrastructureAsync();

app.MapGet("/", () => "Hello World!");

app.Run();
