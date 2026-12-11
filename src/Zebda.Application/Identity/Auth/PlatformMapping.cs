using DomainPlatform = Zebda.Domain.Identity.DevicePlatform;

namespace Zebda.Application.Identity.Auth;

internal static class PlatformMapping
{
    public static DomainPlatform ToDomain(this DevicePlatform platform) => platform switch
    {
        DevicePlatform.Ios => DomainPlatform.Ios,
        DevicePlatform.Web => DomainPlatform.Web,
        _ => DomainPlatform.Android,
    };
}
