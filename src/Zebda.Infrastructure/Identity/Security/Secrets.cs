using Microsoft.Extensions.Hosting;

namespace Zebda.Infrastructure.Identity.Security;

/// <summary>Where ephemeral (generated) secrets are acceptable: Development, Testing and build-time OpenAPI generation.</summary>
public static class Secrets
{
    public const string TestingEnvironment = "Testing";

    public static bool EphemeralAllowed(IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return environment.IsDevelopment() || environment.IsEnvironment(TestingEnvironment);
    }
}
