using Zebda.ApiClient;
using Zebda.Web.Components;

var builder = WebApplication.CreateBuilder(args);

// Static server-side rendering only: no interactive render modes, no WebAssembly.
builder.Services.AddRazorComponents();
builder.Services.AddZebdaApiClient(builder.Configuration);

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
}

app.UseStatusCodePagesWithReExecute("/not-found");
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>();

await app.RunAsync();

/// <summary>Entry point; partial so <c>WebApplicationFactory&lt;Program&gt;</c> can reference it.</summary>
public partial class Program;
