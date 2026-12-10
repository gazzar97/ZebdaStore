using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using Zebda.Admin.Components.Shared;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

public class ApiStatusTests : BunitContext
{
    public ApiStatusTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
    }

    [Fact]
    public void ShowsServerUp_WhenPingSucceeds()
    {
        Services.AddSingleton(FakeApi.Up());

        var cut = Render<ApiStatus>();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("الخادم يعمل"));
        cut.Markup.ShouldNotContain("تعذّر الاتصال بالخادم");
    }

    [Fact]
    public void ShowsServerDown_WhenPingThrows()
    {
        Services.AddSingleton(FakeApi.Down());

        var cut = Render<ApiStatus>();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("تعذّر الاتصال بالخادم"));
        cut.Markup.ShouldNotContain("الخادم يعمل");
    }

    [Fact]
    public void ShowsCheckingState_WhilePingIsPending()
    {
        var pending = new TaskCompletionSource<PingResponse>();
        var api = NSubstitute.Substitute.For<IZebdaApiClient>();
#pragma warning disable xUnit1051 // The component calls the overload without a token.
        NSubstitute.SubstituteExtensions.Returns(api.PingAsync(), pending.Task);
#pragma warning restore xUnit1051
        Services.AddSingleton(api);

        var cut = Render<ApiStatus>();

        cut.Markup.ShouldContain("جارٍ التحقق من الاتصال بالخادم");
        pending.SetResult(new PingResponse { Status = "ok" });
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("الخادم يعمل"));
    }
}
