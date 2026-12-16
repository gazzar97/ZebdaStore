using System.Security.Claims;
using Zebda.Api.Http.Auth;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AUTH (D-055): <see cref="AccessEndpointExtensions.GetOtpSignInTime"/> reads <c>amr</c> + <c>auth_time</c> defensively.</summary>
public class OtpSignInTimeTests
{
    private static ClaimsPrincipal User(params (string Type, string Value)[] claims) =>
        new(new ClaimsIdentity(claims.Select(c => new Claim(c.Type, c.Value)), "test"));

    [Fact]
    public void OtpAmrWithAuthTime_ReturnsTheTime()
    {
        var user = User(("amr", "pwd"), ("amr", "otp"), ("auth_time", "1797415200"));

        user.GetOtpSignInTime().ShouldBe(DateTimeOffset.FromUnixTimeSeconds(1797415200));
    }

    [Theory]
    [InlineData("pwd", "1797415200")]
    [InlineData("OTP", "1797415200")]
    [InlineData("otp", "")]
    [InlineData("otp", "-5")]
    [InlineData("otp", "12.5")]
    [InlineData("otp", "99999999999999999")]
    public void OtherMethodsOrMalformedTimes_ReturnNull(string amr, string authTime) =>
        User(("amr", amr), ("auth_time", authTime)).GetOtpSignInTime().ShouldBeNull();

    [Fact]
    public void NoClaims_OrNoUser_ReturnNull()
    {
        User().GetOtpSignInTime().ShouldBeNull();
        User(("amr", "otp")).GetOtpSignInTime().ShouldBeNull();
        ((ClaimsPrincipal)null!).GetOtpSignInTime().ShouldBeNull();
    }
}
