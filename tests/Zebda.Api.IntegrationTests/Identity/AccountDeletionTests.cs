using System.Net;
using System.Text.Json;
using Hangfire;
using Hangfire.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Identity.Jobs;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 14–15: account deletion, anonymisation and purge jobs.</summary>
[Collection(ApiCollection.Name)]
public class AccountDeletionTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<int> RunAsync<TJob>(Func<TJob, Task<int>> run)
        where TJob : notnull
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await run(scope.ServiceProvider.GetRequiredService<TJob>());
    }

    [Fact]
    public async Task DeleteMe_MarksPendingDeletion_RevokesTokens_AndClearsPushTokens()
    {
        var session = await factory.SignInCompleteCustomerAsync();
        await factory.Client(session.AccessToken).PutAsync("/api/v1/me/devices/current", JsonContent(new { deviceId = session.DeviceId, platform = "Android", fcmToken = "fcm-del" }), Ct);

        var response = await factory.Client(session.AccessToken).DeleteAsync("/api/v1/me", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await using var db = factory.CreateDbContext();
        var customer = await db.Customers.Include(c => c.Devices).SingleAsync(c => c.Id == session.CustomerId, Ct);
        customer.Status.ShouldBe(CustomerStatus.PendingDeletion);
        customer.DeletionRequestedAt.ShouldNotBeNull();
        customer.Devices.ShouldAllBe(d => d.FcmToken == null);
        (await db.RefreshTokens.Where(t => t.CustomerId == session.CustomerId).ToListAsync(Ct)).ShouldAllBe(t => t.RevokedAt != null);
        await (await factory.Client(session.AccessToken).GetAsync("/api/v1/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
    }

    [Fact]
    public async Task DeleteMe_WhenABlockerSaysNo_Returns409_AndChangesNothing()
    {
        var session = await factory.SignInCompleteCustomerAsync();
        factory.DeletionBlocker.Block(session.CustomerId);

        var response = await factory.Client(session.AccessToken).DeleteAsync("/api/v1/me", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "profile.deletion_blocked");
        await using var db = factory.CreateDbContext();
        (await db.Customers.SingleAsync(c => c.Id == session.CustomerId, Ct)).Status.ShouldBe(CustomerStatus.Active);
        (await db.RefreshTokens.Where(t => t.CustomerId == session.CustomerId).ToListAsync(Ct)).ShouldAllBe(t => t.RevokedAt == null);
    }

    [Fact]
    public async Task AnonymiseJob_AfterThirtyDays_TombstonesTheCustomer_Once_AndFreesThePhone()
    {
        var session = await factory.SignInCompleteCustomerAsync();
        var client = factory.Client(session.AccessToken);
        await client.PostAsync("/api/v1/me/addresses", JsonContent(new { label = "البيت", governorate = "الجيزة", cityArea = "الدقي", street = "شارع التحرير" }), Ct);
        (await client.DeleteAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var phone = IdentityTestHelpers.ToE164(session.Phone);

        // Before 30 days nothing happens to this customer.
        using (factory.Clock.Travel(TimeSpan.FromDays(29)))
        {
            await RunAsync<AnonymiseCustomersJob>(j => j.RunAsync(Ct));
        }

        await using (var db = factory.CreateDbContext())
        {
            (await db.Customers.SingleAsync(c => c.Id == session.CustomerId, Ct)).Status.ShouldBe(CustomerStatus.PendingDeletion);
        }

        using (factory.Clock.Travel(TimeSpan.FromDays(30).Add(TimeSpan.FromMinutes(1))))
        {
            await RunAsync<AnonymiseCustomersJob>(j => j.RunAsync(Ct));
            await RunAsync<AnonymiseCustomersJob>(j => j.RunAsync(Ct));
        }

        await using (var db = factory.CreateDbContext())
        {
            var customer = await db.Customers.Include(c => c.Addresses).Include(c => c.Devices).SingleAsync(c => c.Id == session.CustomerId, Ct);
            customer.Status.ShouldBe(CustomerStatus.Deleted);
            customer.PhoneE164.ShouldBe("deleted:" + session.CustomerId.ToString().ToLowerInvariant());
            customer.PhoneE164.ShouldNotContain(phone[3..]);
            customer.FullName.ShouldBe("عميل محذوف");
            customer.Email.ShouldBeNull();
            customer.Addresses.ShouldBeEmpty();
            customer.Devices.ShouldBeEmpty();
            (await db.RefreshTokens.CountAsync(t => t.CustomerId == session.CustomerId, Ct)).ShouldBe(0);
        }

        var events = await factory.QueryAsync(
            $"SELECT type, payload::text FROM platform.outbox_messages WHERE payload->>'customerId' = '{session.CustomerId}'",
            r => (Type: r.GetString(0), Payload: r.GetString(1)));
        var anonymised = events.ShouldHaveSingleItem();
        anonymised.Type.ShouldBe("Zebda.Application.Identity.Contracts.CustomerAnonymized");
        JsonDocument.Parse(anonymised.Payload).RootElement.GetProperty("customerId").GetGuid().ShouldBe(session.CustomerId);

        // The phone can register again as a brand-new customer.
        using var travel = factory.Clock.Travel(TimeSpan.FromSeconds(61));
        var fresh = await factory.SignInCustomerAsync(session.Phone);
        fresh.CustomerId.ShouldNotBe(session.CustomerId);
    }

    [Fact]
    public async Task AnonymiseJob_CustomerReactivatedAfterSelection_StaysActive_WithPhoneNameAndRefreshToken()
    {
        var session = await factory.SignInCompleteCustomerAsync("منى سالم");
        (await factory.Client(session.AccessToken).DeleteAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var phone = IdentityTestHelpers.ToE164(session.Phone);

        using var travel = factory.Clock.Travel(TimeSpan.FromDays(30).Add(TimeSpan.FromMinutes(1)));
        await using var scope = factory.Services.CreateAsyncScope();
        var job = scope.ServiceProvider.GetRequiredService<AnonymiseCustomersJob>();
        var now = factory.Clock.GetUtcNow();

        // 1. The job selects the customer as due ...
        var due = (await job.SelectDueAsync(now, [], Ct)).Where(d => d.Id == session.CustomerId).ToList();
        due.ShouldHaveSingleItem().PhoneE164.ShouldBe(phone);

        // 2. ... the customer signs in again before it is processed (D-033 reactivation) ...
        var reactivated = await factory.SignInCustomerAsync(session.Phone);
        reactivated.CustomerId.ShouldBe(session.CustomerId);

        // 3. ... and processing re-checks under the phone lock and leaves the customer alone.
        (await job.ProcessAsync(due, now, Ct)).ShouldBe(0);

        await using var db = factory.CreateDbContext();
        var customer = await db.Customers.SingleAsync(c => c.Id == session.CustomerId, Ct);
        customer.Status.ShouldBe(CustomerStatus.Active);
        customer.PhoneE164.ShouldBe(phone);
        customer.FullName.ShouldBe("منى سالم");
        customer.DeletionRequestedAt.ShouldBeNull();
        (await db.RefreshTokens.CountAsync(t => t.CustomerId == session.CustomerId && t.RevokedAt == null, Ct)).ShouldBe(1);
        var refreshed = await factory.Client().PostAsync("/api/v1/auth/token/refresh", JsonContent(new { refreshToken = reactivated.RefreshToken, deviceId = reactivated.DeviceId }), Ct);
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await factory.QueryAsync(
            $"SELECT count(*) FROM platform.outbox_messages WHERE payload->>'customerId' = '{session.CustomerId}'",
            r => r.GetInt64(0))).Single().ShouldBe(0);
    }

    [Fact]
    public async Task AnonymiseJob_PhoneLock_IsTheLockOtpVerifyWaitsFor()
    {
        var session = await factory.SignInCompleteCustomerAsync();
        (await factory.Client(session.AccessToken).DeleteAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        using var travel = factory.Clock.Travel(TimeSpan.FromDays(30).Add(TimeSpan.FromMinutes(1)));
        var challenge = await factory.RequestOtpAsync(session.Phone);
        var code = factory.Sms.LastCodeFor(IdentityTestHelpers.ToE164(session.Phone));

        // Hold the lock the job takes per customer (same key) while a verify for that phone comes in: it must wait.
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Zebda.Infrastructure.Persistence.ZebdaDbContext>();
        var job = scope.ServiceProvider.GetRequiredService<AnonymiseCustomersJob>();
        var now = factory.Clock.GetUtcNow();
        var due = (await job.SelectDueAsync(now, [], Ct)).Where(d => d.Id == session.CustomerId).ToList();
        Task<HttpResponseMessage> verify;
        await using (var transaction = await db.Database.BeginTransactionAsync(Ct))
        {
            await scope.ServiceProvider.GetRequiredService<Zebda.Application.Identity.Abstractions.IPhoneLock>().LockAsync(due.Single().PhoneE164, Ct);
            verify = factory.VerifyOtpAsync(challenge.GetProperty("challengeId").GetGuid(), code, "device-" + Guid.NewGuid().ToString("N"));
            await Task.Delay(TimeSpan.FromMilliseconds(500), Ct);
            verify.IsCompleted.ShouldBeFalse();
            await transaction.RollbackAsync(Ct);
        }

        (await verify).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PurgeOtpChallengesJob_DeletesOnlyChallengesOlderThanSevenDays()
    {
        var old = Guid.CreateVersion7();
        var recent = Guid.CreateVersion7();
        await factory.ExecuteAsync(
            $"""
            INSERT INTO identity.otp_challenges (id, phone_e164, code_hash, expires_at, attempts, created_at) VALUES
            ('{old}', '+201000000001', '\x00', now() - interval '8 days' + interval '5 minutes', 0, now() - interval '8 days'),
            ('{recent}', '+201000000001', '\x00', now() - interval '6 days' + interval '5 minutes', 0, now() - interval '6 days')
            """);

        await RunAsync<PurgeOtpChallengesJob>(j => j.RunAsync(Ct));

        var remaining = await factory.QueryAsync($"SELECT id FROM identity.otp_challenges WHERE id IN ('{old}', '{recent}')", r => r.GetGuid(0));
        remaining.ShouldBe([recent]);
    }

    [Fact]
    public async Task PurgeRefreshTokensJob_DeletesOnlyTokensExpiredMoreThanThirtyDaysAgo_InBothTables()
    {
        var customer = await factory.SignInCustomerAsync();
        var admin = await factory.CreateAdminAsync(["CatalogManager"]);
        var ids = Enumerable.Range(0, 4).Select(_ => Guid.CreateVersion7()).ToArray();
        await factory.ExecuteAsync(
            $"""
            INSERT INTO identity.refresh_tokens (id, customer_id, family_id, token_hash, device_id, expires_at, created_at) VALUES
            ('{ids[0]}', '{customer.CustomerId}', '{Guid.CreateVersion7()}', '\x{Convert.ToHexString(Guid.NewGuid().ToByteArray())}', 'd', now() - interval '31 days', now() - interval '61 days'),
            ('{ids[1]}', '{customer.CustomerId}', '{Guid.CreateVersion7()}', '\x{Convert.ToHexString(Guid.NewGuid().ToByteArray())}', 'd', now() - interval '29 days', now() - interval '59 days');
            INSERT INTO identity.admin_refresh_tokens (id, admin_user_id, family_id, token_hash, expires_at, session_expires_at, created_at) VALUES
            ('{ids[2]}', '{admin.Id}', '{Guid.CreateVersion7()}', '\x{Convert.ToHexString(Guid.NewGuid().ToByteArray())}', now() - interval '31 days', now() - interval '31 days', now() - interval '32 days'),
            ('{ids[3]}', '{admin.Id}', '{Guid.CreateVersion7()}', '\x{Convert.ToHexString(Guid.NewGuid().ToByteArray())}', now() - interval '29 days', now() - interval '29 days', now() - interval '30 days')
            """);

        await RunAsync<PurgeRefreshTokensJob>(j => j.RunAsync(Ct));

        var list = string.Join(", ", ids.Select(i => $"'{i}'"));
        var remaining = await factory.QueryAsync(
            $"SELECT id FROM identity.refresh_tokens WHERE id IN ({list}) UNION ALL SELECT id FROM identity.admin_refresh_tokens WHERE id IN ({list})",
            r => r.GetGuid(0));
        remaining.ShouldBe([ids[1], ids[3]], ignoreOrder: true);
        (await factory.QueryAsync($"SELECT count(*) FROM identity.refresh_tokens WHERE customer_id = '{customer.CustomerId}'", r => r.GetInt64(0))).Single().ShouldBe(2);
    }

    [Theory]
    [InlineData(AnonymiseCustomersJob.JobId)]
    [InlineData(PurgeOtpChallengesJob.JobId)]
    [InlineData(PurgeRefreshTokensJob.JobId)]
    public async Task IdentityJobs_AreRegisteredAsDailyRecurringJobs(string jobId)
    {
        var storage = factory.Services.GetRequiredService<JobStorage>();
        var deadline = DateTime.UtcNow.AddSeconds(20);
        List<RecurringJobDto> jobs;
        do
        {
            using var connection = storage.GetConnection();
            jobs = connection.GetRecurringJobs();
            if (jobs.Any(j => j.Id == jobId))
            {
                break;
            }

            await Task.Delay(200, Ct);
        }
        while (DateTime.UtcNow < deadline);

        jobs.Where(j => j.Id == jobId).ShouldHaveSingleItem().Cron.ShouldBe(Cron.Daily());
    }

    [Fact]
    public async Task AnonymiseJob_ClearsPasswordAndLockout_AndKeepsVerification()
    {
        // AUTH (D-055) AC 17.
        var session = await factory.SignInCustomerWithPasswordAsync("Anon-Pass-1");
        for (var i = 0; i < 5; i++)
        {
            await factory.PasswordLoginAsync(session.Phone, "Wrong-Pass-1");
        }

        (await factory.Client(session.AccessToken).DeleteAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        DateTimeOffset? verifiedAt;
        await using (var before = factory.CreateDbContext())
        {
            var pending = await before.Customers.AsNoTracking().SingleAsync(c => c.Id == session.CustomerId, Ct);
            pending.LockoutUntil.ShouldNotBeNull();
            verifiedAt = pending.VerifiedAt;
        }

        using (factory.Clock.Travel(TimeSpan.FromDays(30).Add(TimeSpan.FromMinutes(1))))
        {
            await RunAsync<AnonymiseCustomersJob>(j => j.RunAsync(Ct));
        }

        var row = (await factory.QueryAsync(
            $"""
            SELECT status, password_hash IS NULL, password_set_at IS NULL, lockout_until IS NULL, failed_login_count, is_verified, verified_at
            FROM identity.customers WHERE id = '{session.CustomerId}'
            """,
            r => (Status: r.GetString(0), NoHash: r.GetBoolean(1), NoSetAt: r.GetBoolean(2), NoLockout: r.GetBoolean(3), Count: r.GetInt32(4),
                Verified: r.GetBoolean(5), VerifiedAt: r.GetFieldValue<DateTimeOffset>(6)))).Single();
        row.Status.ShouldBe("Deleted");
        row.NoHash.ShouldBeTrue();
        row.NoSetAt.ShouldBeTrue();
        row.NoLockout.ShouldBeTrue();
        row.Count.ShouldBe(0);
        row.Verified.ShouldBeTrue();
        row.VerifiedAt.ShouldBe(verifiedAt!.Value);
    }

    private static System.Net.Http.Json.JsonContent JsonContent(object value) => System.Net.Http.Json.JsonContent.Create(value);
}
