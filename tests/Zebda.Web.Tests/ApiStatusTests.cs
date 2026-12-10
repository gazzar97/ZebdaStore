using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Web.Components.Shared;

namespace Zebda.Web.Tests;

public class ApiStatusTests : BunitContext
{
    [Fact]
    public void ShowsServerUp_WhenPingSucceeds()
    {
        Services.AddSingleton(FakeApi.Up());

        var cut = Render<ApiStatus>();

        cut.WaitForAssertion(() => cut.Find("[data-state=up]").TextContent.ShouldBe("الخادم يعمل"));
    }

    [Fact]
    public void ShowsServerDown_WhenPingThrows()
    {
        Services.AddSingleton(FakeApi.Down());

        var cut = Render<ApiStatus>();

        cut.WaitForAssertion(() => cut.Find("[data-state=down]").TextContent.ShouldBe("تعذّر الاتصال بالخادم"));
    }
}
