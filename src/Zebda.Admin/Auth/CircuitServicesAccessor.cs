using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Zebda.Admin.Auth;

/// <summary>
/// Gives code running in another DI scope (e.g. <see cref="AdminAuthHandler"/> created by
/// <see cref="IHttpClientFactory"/>) the services of the current circuit — the documented "access server-side
/// Blazor services from a different DI scope" pattern.
/// </summary>
public sealed class CircuitServicesAccessor
{
    private static readonly AsyncLocal<IServiceProvider?> BlazorServices = new();

    public IServiceProvider? Services
    {
        get => BlazorServices.Value;
        set => BlazorServices.Value = value;
    }
}

/// <summary>Sets <see cref="CircuitServicesAccessor.Services"/> for every inbound circuit activity.</summary>
public sealed class ServicesAccessorCircuitHandler(IServiceProvider services, CircuitServicesAccessor servicesAccessor) : CircuitHandler
{
    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(Func<CircuitInboundActivityContext, Task> next) =>
        async context =>
        {
            servicesAccessor.Services = services;
            try
            {
                await next(context);
            }
            finally
            {
                servicesAccessor.Services = null;
            }
        };
}
