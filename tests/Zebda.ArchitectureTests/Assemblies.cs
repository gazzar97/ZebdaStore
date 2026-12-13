using System.Reflection;

namespace Zebda.ArchitectureTests;

internal static class Assemblies
{
    public static readonly Assembly Domain = typeof(Zebda.Domain.Common.Entity).Assembly;
    public static readonly Assembly Application = typeof(Zebda.Application.AssemblyReference).Assembly;
    public static readonly Assembly Infrastructure = typeof(Zebda.Infrastructure.DependencyInjection).Assembly;
    public static readonly Assembly Api = typeof(Zebda.Api.Hosting.ApiSetup).Assembly;
    public static readonly Assembly ApiClient = typeof(Zebda.ApiClient.IZebdaApiClient).Assembly;
    public static readonly Assembly Admin = typeof(Zebda.Admin.Components.App).Assembly;
    public static readonly Assembly Web = typeof(Zebda.Web.Components.App).Assembly;
    public static readonly Assembly Ui = typeof(Zebda.Ui.ZebdaTokens).Assembly;

    public static IReadOnlyList<Assembly> All { get; } = [Domain, Application, Infrastructure, Api, ApiClient, Admin, Web, Ui];
}
