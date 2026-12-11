using Zebda.Domain.Identity;

namespace Zebda.Domain.Tests.Identity;

public class RefreshTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Issue_ExpiresAfterTheLifetime()
    {
        var token = RefreshToken.Issue(Guid.CreateVersion7(), Guid.CreateVersion7(), [1], "device", Now, TimeSpan.FromDays(30));

        token.ExpiresAt.ShouldBe(Now.AddDays(30));
        token.IsActive(Now.AddDays(30).AddTicks(-1)).ShouldBeTrue();
        token.IsActive(Now.AddDays(30)).ShouldBeFalse();
        token.WasRotated.ShouldBeFalse();
    }

    [Fact]
    public void Rotate_RevokesAndLinksTheSuccessorInTheSameFamily()
    {
        var token = RefreshToken.Issue(Guid.CreateVersion7(), Guid.CreateVersion7(), [1], "device", Now, TimeSpan.FromDays(30));

        var next = token.Rotate([2], Now.AddDays(10), TimeSpan.FromDays(30));

        token.RevokedAt.ShouldBe(Now.AddDays(10));
        token.ReplacedById.ShouldBe(next.Id);
        token.WasRotated.ShouldBeTrue();
        token.IsActive(Now.AddDays(10)).ShouldBeFalse();
        next.FamilyId.ShouldBe(token.FamilyId);
        next.CustomerId.ShouldBe(token.CustomerId);
        next.DeviceId.ShouldBe("device");
        next.ExpiresAt.ShouldBe(Now.AddDays(40));
    }

    [Fact]
    public void Revoke_KeepsTheFirstRevocationTime()
    {
        var token = RefreshToken.Issue(Guid.CreateVersion7(), Guid.CreateVersion7(), [1], "device", Now, TimeSpan.FromDays(30));

        token.Revoke(Now.AddHours(1));
        token.Revoke(Now.AddHours(2));

        token.RevokedAt.ShouldBe(Now.AddHours(1));
    }
}

public class AdminRefreshTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Idle = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan Session = TimeSpan.FromHours(12);

    [Fact]
    public void StartSession_ExpiresAfterTheIdleWindow_WithinTheSession()
    {
        var token = AdminRefreshToken.StartSession(Guid.CreateVersion7(), [1], Now, Idle, Session);

        token.ExpiresAt.ShouldBe(Now.AddMinutes(30));
        token.SessionExpiresAt.ShouldBe(Now.AddHours(12));
        token.IsActive(Now.AddMinutes(29)).ShouldBeTrue();
        token.IsActive(Now.AddMinutes(30)).ShouldBeFalse();
    }

    [Fact]
    public void Rotate_KeepsTheSessionEnd_AndCapsTheIdleExpiryAtIt()
    {
        var token = AdminRefreshToken.StartSession(Guid.CreateVersion7(), [1], Now, Idle, Session);

        var late = token.Rotate([2], Now.AddHours(11).AddMinutes(50), Idle);

        token.WasRotated.ShouldBeTrue();
        token.ReplacedById.ShouldBe(late.Id);
        token.RevokedAt.ShouldBe(Now.AddHours(11).AddMinutes(50));
        late.FamilyId.ShouldBe(token.FamilyId);
        late.SessionExpiresAt.ShouldBe(Now.AddHours(12));
        late.ExpiresAt.ShouldBe(Now.AddHours(12));
        late.IsActive(Now.AddHours(12)).ShouldBeFalse();
    }

    [Fact]
    public void Revoke_IsIdempotent()
    {
        var token = AdminRefreshToken.StartSession(Guid.CreateVersion7(), [1], Now, Idle, Session);

        token.Revoke(Now.AddMinutes(1));
        token.Revoke(Now.AddMinutes(2));

        token.RevokedAt.ShouldBe(Now.AddMinutes(1));
        token.IsActive(Now.AddMinutes(1)).ShouldBeFalse();
    }
}
