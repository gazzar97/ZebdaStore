using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Identity.Abstractions;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Identity.Jobs;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>
/// P4 Part B (B6) AC 10, phone-lock test: block takes the per-phone advisory lock of OTP verify and the anonymisation
/// job before it reads the customer, so racing the job for a <c>PendingDeletion</c> customer past 30 days always ends
/// in <c>409</c> and an anonymised customer — never a <c>Blocked</c> tombstone, never a lost anonymisation.
/// </summary>
[Collection(ApiCollection.Name)]
public class BlockCustomerConcurrencyTests(ZebdaApiFactory factory)
{
    private static readonly TimeSpan PastGracePeriod = TimeSpan.FromDays(30).Add(TimeSpan.FromMinutes(1));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<HttpResponseMessage> BlockAsync(HttpClient admin, Guid customerId) =>
        admin.PostAsJsonAsync($"/api/v1/admin/customers/{customerId}/block", new { reason = "عميل مسيء" }, Ct);

    /// <summary>Advisory lock keys other sessions are waiting for (bigint key = classid &lt;&lt; 32 | objid).</summary>
    private Task<List<long>> WaitingAdvisoryKeysAsync() =>
        factory.QueryAsync(
            "SELECT (classid::bigint << 32) | objid::bigint FROM pg_locks WHERE locktype = 'advisory' AND NOT granted",
            r => r.GetInt64(0));

    private async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!await condition())
        {
            DateTime.UtcNow.ShouldBeLessThan(deadline, "timed out waiting for the lock request");
            await Task.Delay(50, Ct);
        }
    }

    [Fact]
    public async Task Block_And_OtpVerify_WaitOnTheSamePhoneAdvisoryKey_TheAnonymisationJobHolds()
    {
        var customer = await factory.SignInCompleteCustomerAsync();
        var phone = IdentityTestHelpers.ToE164(customer.Phone);
        var admin = await factory.SuperAdminClientAsync();
        var key = AdvisoryLockKeys.KeyOf("identity:phone:" + phone);

        using var travel = factory.Clock.Travel(TimeSpan.FromSeconds(61));
        var challenge = await factory.RequestOtpAsync(customer.Phone);
        var code = factory.Sms.LastCodeFor(phone);

        // Hold the per-phone lock exactly as the anonymisation job does (IPhoneLock in its own transaction).
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ZebdaDbContext>();
        Task<HttpResponseMessage> block;
        Task<HttpResponseMessage> verify;
        await using (var transaction = await db.Database.BeginTransactionAsync(Ct))
        {
            await scope.ServiceProvider.GetRequiredService<IPhoneLock>().LockAsync(phone, Ct);

            block = BlockAsync(admin, customer.CustomerId);
            await WaitUntilAsync(async () => (await WaitingAdvisoryKeysAsync()).Count(k => k == key) == 1);
            verify = factory.VerifyOtpAsync(challenge.GetProperty("challengeId").GetGuid(), code, customer.DeviceId);
            await WaitUntilAsync(async () => (await WaitingAdvisoryKeysAsync()).Count(k => k == key) == 2);

            await Task.Delay(TimeSpan.FromMilliseconds(300), Ct);
            block.IsCompleted.ShouldBeFalse();
            verify.IsCompleted.ShouldBeFalse();
            await transaction.RollbackAsync(Ct);
        }

        (await block).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        // Whichever ran second: verify after block → 403 customer.blocked; verify first → signed in, then blocked.
        var verified = await verify;
        verified.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.Forbidden);
        (await factory.QueryAsync($"SELECT status FROM identity.customers WHERE id = '{customer.CustomerId}'", r => r.GetString(0))).Single().ShouldBe("Blocked");
    }

    [Fact]
    public async Task Block_RacingTheAnonymisationJob_Is409_AndTheCustomerIsAnonymised_EveryRound()
    {
        const int rounds = 5;
        var customers = new List<Guid>();
        for (var i = 0; i < rounds; i++)
        {
            var session = await factory.SignInCompleteCustomerAsync();
            (await factory.Client(session.AccessToken).DeleteAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
            customers.Add(session.CustomerId);
        }

        using var travel = factory.Clock.Travel(PastGracePeriod);
        var admin = await factory.SuperAdminClientAsync(); // after the travel: a token from before would have expired
        foreach (var customerId in customers)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var job = scope.ServiceProvider.GetRequiredService<AnonymiseCustomersJob>();
            var now = factory.Clock.GetUtcNow();
            var due = (await job.SelectDueAsync(now, [], Ct)).Where(d => d.Id == customerId).ToList();
            due.ShouldHaveSingleItem();

            var anonymise = Task.Run(() => job.ProcessAsync(due, now, Ct), Ct);
            var block = BlockAsync(admin, customerId);
            await Task.WhenAll(anonymise, block);

            // Job first → the block reads Deleted; block first → it reads PendingDeletion. Both are 409.
            await (await block).ShouldBeProblemAsync(HttpStatusCode.Conflict, "customer.status_transition_invalid");
            (await anonymise).ShouldBe(1);
            await using var db = factory.CreateDbContext();
            var row = await db.Customers.AsNoTracking().SingleAsync(c => c.Id == customerId, Ct);
            row.Status.ShouldBe(CustomerStatus.Deleted);
            row.PhoneE164.ShouldBe(Customer.Tombstone(customerId));
            row.BlockedReason.ShouldBeNull();
        }

        (await factory.QueryAsync(
            $"SELECT count(*) FROM platform.outbox_messages WHERE type = 'Zebda.Application.Identity.Contracts.CustomerAnonymized' AND payload->>'customerId' IN ({string.Join(", ", customers.Select(c => $"'{c}'"))})",
            r => r.GetInt64(0))).Single().ShouldBe(rounds);
    }
}
