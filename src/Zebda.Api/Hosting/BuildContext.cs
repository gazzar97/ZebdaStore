using System.Reflection;

namespace Zebda.Api.Hosting;

/// <summary>Detects build-time OpenAPI generation (Microsoft.Extensions.ApiDescription.Server runs the app via GetDocument.Insider).</summary>
internal static class BuildContext
{
    public static bool IsOpenApiGeneration { get; } =
        string.Equals(Assembly.GetEntryAssembly()?.GetName().Name, "GetDocument.Insider", StringComparison.Ordinal);
}
