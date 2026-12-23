using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 27: the committed OpenAPI document matches the P1 contract table.</summary>
public class IdentityOpenApiTests
{
    public static TheoryData<string, string, string, string, string?> Operations => new()
    {
        { "post", "/api/v1/auth/otp/request", "Auth", "RequestOtp", null },
        { "post", "/api/v1/auth/otp/verify", "Auth", "VerifyOtp", null },
        { "post", "/api/v1/auth/token/refresh", "Auth", "RefreshToken", null },
        { "post", "/api/v1/auth/login/options", "Auth", "GetLoginOptions", null },
        { "post", "/api/v1/auth/password/login", "Auth", "PasswordLogin", null },
        { "put", "/api/v1/me/password", "Profile", "SetMyPassword", "Customer" },
        { "post", "/api/v1/auth/logout", "Auth", "Logout", "Customer" },
        { "get", "/api/v1/me", "Profile", "GetMe", "Customer" },
        { "put", "/api/v1/me", "Profile", "UpdateMe", "Customer" },
        { "delete", "/api/v1/me", "Profile", "DeleteMe", "Customer" },
        { "get", "/api/v1/me/addresses", "Profile", "ListAddresses", "Customer" },
        { "post", "/api/v1/me/addresses", "Profile", "CreateAddress", "Customer" },
        { "put", "/api/v1/me/addresses/{id}", "Profile", "UpdateAddress", "Customer" },
        { "delete", "/api/v1/me/addresses/{id}", "Profile", "DeleteAddress", "Customer" },
        { "put", "/api/v1/me/devices/current", "Profile", "RegisterCurrentDevice", "Customer" },
        { "post", "/api/v1/admin/auth/login", "AdminAuth", "AdminLogin", null },
        { "post", "/api/v1/admin/auth/refresh", "AdminAuth", "AdminRefresh", null },
        { "post", "/api/v1/admin/auth/logout", "AdminAuth", "AdminLogout", "Admin" },
        { "get", "/api/v1/admin/me", "AdminAuth", "GetAdminMe", "Admin" },
        { "put", "/api/v1/admin/me/password", "AdminAuth", "ChangeAdminPassword", "Admin" },
        { "get", "/api/v1/admin/admin-users", "AdminUsers", "ListAdminUsers", "Admin" },
        { "get", "/api/v1/admin/admin-users/{id}", "AdminUsers", "GetAdminUser", "Admin" },
        { "post", "/api/v1/admin/admin-users", "AdminUsers", "CreateAdminUser", "Admin" },
        { "put", "/api/v1/admin/admin-users/{id}", "AdminUsers", "UpdateAdminUser", "Admin" },
        { "delete", "/api/v1/admin/admin-users/{id}", "AdminUsers", "DeactivateAdminUser", "Admin" },
        { "post", "/api/v1/admin/admin-users/{id}/reset-password", "AdminUsers", "ResetAdminUserPassword", "Admin" },
        { "get", "/api/v1/admin/roles", "AdminRoles", "ListRoles", "Admin" },
        { "get", "/api/v1/admin/roles/{id}", "AdminRoles", "GetRole", "Admin" },
        { "post", "/api/v1/admin/roles", "AdminRoles", "CreateRole", "Admin" },
        { "put", "/api/v1/admin/roles/{id}", "AdminRoles", "UpdateRole", "Admin" },
        { "delete", "/api/v1/admin/roles/{id}", "AdminRoles", "DeleteRole", "Admin" },
        { "get", "/api/v1/admin/permissions", "AdminRoles", "ListPermissions", "Admin" },
        { "get", "/api/v1/admin/audit-logs", "AdminAudit", "ListAuditLogs", "Admin" },
    };

    private static readonly Lazy<JsonElement> Document = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Zebda.ApiClient", "openapi", "v1.json"))).RootElement.Clone());

    private static JsonElement Schemas => Document.Value.GetProperty("components").GetProperty("schemas");

    [Theory]
    [MemberData(nameof(Operations))]
    public void Operation_HasOperationIdTagSummaryAndSecurity(string method, string path, string tag, string operationId, string? scheme)
    {
        var operation = Document.Value.GetProperty("paths").GetProperty(path).GetProperty(method);

        operation.GetProperty("operationId").GetString().ShouldBe(operationId);
        operation.GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ShouldBe([tag]);
        ProblemAssertions.IsArabic(operation.GetProperty("summary").GetString()).ShouldBeTrue();
        if (scheme is null)
        {
            (operation.TryGetProperty("security", out var none) && none.GetArrayLength() > 0).ShouldBeFalse();
        }
        else
        {
            operation.GetProperty("security").EnumerateArray().Single().EnumerateObject().Single().Name.ShouldBe(scheme);
        }
    }

    [Theory]
    [InlineData("/api/v1/admin/admin-users/{id}")]
    [InlineData("/api/v1/admin/roles/{id}")]
    public void VersionedResources_DocumentETagAndRequiredIfMatch(string path)
    {
        var item = Document.Value.GetProperty("paths").GetProperty(path);

        item.GetProperty("get").GetProperty("responses").GetProperty("200").GetProperty("headers").TryGetProperty("ETag", out _).ShouldBeTrue();
        var ifMatch = item.GetProperty("put").GetProperty("parameters").EnumerateArray()
            .Single(p => p.GetProperty("name").GetString() == "If-Match");
        ifMatch.GetProperty("in").GetString().ShouldBe("header");
        ifMatch.GetProperty("required").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public void SecuritySchemes_AreTheTwoBearerSchemes()
    {
        var schemes = Document.Value.GetProperty("components").GetProperty("securitySchemes");

        foreach (var name in new[] { "Customer", "Admin" })
        {
            schemes.GetProperty(name).GetProperty("type").GetString().ShouldBe("http");
            schemes.GetProperty(name).GetProperty("scheme").GetString().ShouldBe("bearer");
        }
    }

    [Fact]
    public void HandOffSchemas_ExistWithStringEnumsAndRequiredFlags()
    {
        foreach (var name in new[]
        {
            "RequestOtpRequest", "RequestOtpResponse", "VerifyOtpRequest", "CustomerAuthResponse", "AuthCustomer", "RefreshTokenRequest",
            "MeResponse", "UpdateMeRequest", "AddressRequest", "AddressResponse", "RegisterDeviceRequest", "DevicePlatform",
            "AdminLoginRequest", "AdminAuthResponse", "AdminProfile", "AdminRoleRef", "AdminUserResponse", "CreateAdminUserRequest",
            "CreateAdminUserResponse", "UpdateAdminUserRequest", "TemporaryPasswordResponse", "RoleRequest", "RoleResponse",
            "PermissionResponse", "AuditLogEntryResponse", "ChangePasswordRequest", "AdminRefreshRequest",
        })
        {
            Schemas.TryGetProperty(name, out _).ShouldBeTrue(name);
        }

        var platform = Schemas.GetProperty("DevicePlatform");
        platform.GetProperty("type").GetString().ShouldBe("string");
        platform.GetProperty("enum").EnumerateArray().Select(e => e.GetString()).ShouldBe(["Android", "iOS", "Web"]);

        Required("AuthCustomer").ShouldBe(["id", "fullName", "profileComplete", "isNew", "passwordSet"], ignoreOrder: true);
        Required("MeResponse").ShouldContain("email");
        Nullable("MeResponse", "email").ShouldBeTrue();
        Nullable("MeResponse", "fullName").ShouldBeTrue();
        Nullable("MeResponse", "phone").ShouldBeFalse();
        Required("MeResponse").ShouldContain("rewards");
        Nullable("MeResponse", "rewards").ShouldBeFalse();
        Nullable("AddressResponse", "latitude").ShouldBeTrue();
        Required("VerifyOtpRequest").ShouldBe(["challengeId", "code", "deviceId", "platform"], ignoreOrder: true);
        Required("UpdateMeRequest").ShouldBe(["fullName"]);
        Nullable("UpdateMeRequest", "email").ShouldBeTrue();

        var problem = Schemas.GetProperty("ProblemDetails").GetProperty("properties");
        problem.TryGetProperty("code", out _).ShouldBeTrue();
        problem.TryGetProperty("traceId", out _).ShouldBeTrue();
    }

    [Fact]
    public void CustomerPassword_SchemasAndProblemStatuses_MatchTheContract()
    {
        // AUTH (D-055) AC 19.
        foreach (var schema in new[] { "AuthCustomer", "MeResponse", "LoginOptionsResponse" })
        {
            Required(schema).ShouldContain("passwordSet", schema);
            Schemas.GetProperty(schema).GetProperty("properties").GetProperty("passwordSet").GetProperty("type").GetString().ShouldBe("boolean");
        }

        Required("LoginOptionsRequest").ShouldBe(["phone"]);
        Required("PasswordLoginRequest").ShouldBe(["phone", "password", "deviceId", "platform"], ignoreOrder: true);
        Required("SetMyPasswordRequest").ShouldBe(["newPassword"]);
        Nullable("SetMyPasswordRequest", "currentPassword").ShouldBeTrue();
        Nullable("SetMyPasswordRequest", "newPassword").ShouldBeFalse();

        Statuses("post", "/api/v1/auth/login/options").ShouldBe(["200", "400", "429"], ignoreOrder: true);
        Statuses("post", "/api/v1/auth/password/login").ShouldBe(["200", "400", "401", "403", "429"], ignoreOrder: true);
        Statuses("put", "/api/v1/me/password").ShouldBe(["204", "400", "401", "403", "422", "429"], ignoreOrder: true);
    }

    private static List<string> Statuses(string method, string path) =>
        Document.Value.GetProperty("paths").GetProperty(path).GetProperty(method).GetProperty("responses")
            .EnumerateObject().Select(p => p.Name).ToList();

    [Fact]
    public void QueryParameters_AreCamelCase()
    {
        var parameters = Document.Value.GetProperty("paths").GetProperty("/api/v1/admin/audit-logs").GetProperty("get").GetProperty("parameters")
            .EnumerateArray().Select(p => p.GetProperty("name").GetString()).ToList();

        parameters.ShouldBe(["adminUserId", "entityType", "action", "from", "to", "page", "pageSize"], ignoreOrder: true);
    }

    private static List<string> Required(string schema) =>
        Schemas.GetProperty(schema).TryGetProperty("required", out var required)
            ? required.EnumerateArray().Select(r => r.GetString()!).ToList()
            : [];

    private static bool Nullable(string schema, string property)
    {
        var definition = Schemas.GetProperty(schema).GetProperty("properties").GetProperty(property);
        var text = definition.GetRawText();
        return text.Contains("\"null\"", StringComparison.Ordinal) || (definition.TryGetProperty("nullable", out var n) && n.GetBoolean());
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Zebda.sln")))
        {
            directory = directory.Parent;
        }

        return directory!.FullName;
    }
}
