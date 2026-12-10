using Zebda.Api.Endpoints;
using Zebda.Api.Hosting;
using Zebda.Api.Observability;
using Zebda.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// During build-time OpenAPI generation the app starts without a database.
var runtimeServices = !BuildContext.IsOpenApiGeneration;

builder.AddZebdaObservability();
builder.Services.AddZebdaApi();
builder.Services.AddInfrastructure(builder.Configuration, runtimeServices);

var app = builder.Build();

app.UseZebdaPipeline();
app.MapZebdaEndpoints(runtimeServices);

if (runtimeServices)
{
    await app.Services.MigrateDatabaseIfConfiguredAsync();
}

await app.RunAsync();

/// <summary>Entry point; partial so <c>WebApplicationFactory&lt;Program&gt;</c> can reference it.</summary>
public partial class Program;
