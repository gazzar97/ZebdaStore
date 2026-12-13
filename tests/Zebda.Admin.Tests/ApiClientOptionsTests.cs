using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>
/// Image URLs from the API are relative and must resolve against <c>ApiClient:PublicBaseUrl</c> on every OS
/// (on Linux, <c>Uri.TryCreate("/x", UriKind.Absolute)</c> succeeds as <c>file:///x</c>; P2 smoke defect).
/// </summary>
public sealed class ApiClientOptionsTests
{
    private static readonly ApiClientOptions Options = new() { BaseUrl = "http://api:8080", PublicBaseUrl = "http://localhost:5080" };

    [Theory]
    [InlineData("/api/v1/images/x/thumb", "http://localhost:5080/api/v1/images/x/thumb")]
    [InlineData("/api/v1/images/01a26864-b328-7738-869c-02f0788d53a7/medium", "http://localhost:5080/api/v1/images/01a26864-b328-7738-869c-02f0788d53a7/medium")]
    [InlineData("api/v1/images/x/large", "http://localhost:5080/api/v1/images/x/large")]
    [InlineData("https://cdn.example/x.webp", "https://cdn.example/x.webp")]
    [InlineData("http://localhost:5080/api/v1/images/x/thumb", "http://localhost:5080/api/v1/images/x/thumb")]
    public void RelativePaths_ResolveAgainstThePublicOrigin(string input, string expected) =>
        Options.ImageUrl(input).ShouldBe(expected);

    [Fact]
    public void RootedPath_IsNeverTreatedAsAbsolute_EvenWhereTheOsParsesItAsAFileUri()
    {
        // This is what Linux/macOS .NET does with a rooted path; the resolver must not rely on it failing.
        var parsedAsAbsolute = Uri.TryCreate("/api/v1/images/x/thumb", UriKind.Absolute, out var parsed);

        Options.ImageUrl("/api/v1/images/x/thumb").ShouldStartWith("http://localhost:5080/");
        if (parsedAsAbsolute)
        {
            parsed!.Scheme.ShouldBe(Uri.UriSchemeFile);
        }
    }

    [Theory]
    [InlineData("file:///api/v1/images/x/thumb")]
    [InlineData("file:///etc/passwd")]
    [InlineData("javascript:alert(1)")]
    [InlineData("//evil.example/x.webp")]
    public void NonHttpAbsoluteOrProtocolRelativeInputs_AreNotPassedThrough(string input) =>
        Options.ImageUrl(input).ShouldBeNull();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void EmptyValues_AreReturnedUnchanged(string? input) => Options.ImageUrl(input).ShouldBe(input);

    [Fact]
    public void EmptyPublicBaseUrl_FallsBackToBaseUrl() =>
        new ApiClientOptions { BaseUrl = "http://api:8080" }.ImageUrl("/api/v1/images/x/thumb").ShouldBe("http://api:8080/api/v1/images/x/thumb");

    [Fact]
    public void NonHttpOrigin_LeavesThePathRelative() =>
        new ApiClientOptions { BaseUrl = "/relative-only" }.ImageUrl("/api/v1/images/x/thumb").ShouldBe("/api/v1/images/x/thumb");
}
