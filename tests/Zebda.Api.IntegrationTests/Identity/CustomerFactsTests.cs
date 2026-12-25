using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>P5 B3b: what Identity tells the group orders about many customers and devices at once.</summary>
[Collection(ApiCollection.Name)]
public class CustomerFactsTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Summaries_HaveTheFirstNameAndTheStatus_OfKnownCustomersOnly()
    {
        var active = (await factory.SignInCompleteCustomerAsync("عبد الرحمن محمد")).CustomerId;
        var blocked = (await factory.SignInCompleteCustomerAsync("سارة أحمد")).CustomerId;
        var leaving = (await factory.SignInCompleteCustomerAsync("أم كلثوم إبراهيم")).CustomerId;
        var nameless = (await factory.SignInCustomerAsync()).CustomerId;
        var deleted = (await factory.SignInCompleteCustomerAsync("منى علي")).CustomerId;
        var phoneAsName = (await factory.SignInCompleteCustomerAsync("٠١٠ 1234 5678")).CustomerId; // the profile accepts it
        await factory.SetCustomerStatusAsync(blocked, CustomerStatus.Blocked);
        await factory.SetCustomerStatusAsync(leaving, CustomerStatus.PendingDeletion);
        await factory.SetCustomerStatusAsync(deleted, CustomerStatus.Deleted);
        await factory.ExecuteAsync($"UPDATE identity.customers SET full_name = 'عميل محذوف' WHERE id = '{deleted}'");

        await using var scope = factory.Services.CreateAsyncScope();
        var directory = scope.ServiceProvider.GetRequiredService<ICustomerDirectory>();
        var summaries = await directory.GetSummariesAsync([active, blocked, leaving, nameless, deleted, phoneAsName, active, Guid.CreateVersion7()], Ct);

        summaries.ShouldAllBe(s => s.Key == s.Value.CustomerId);
        summaries.Values.Select(s => (s.CustomerId, s.FirstName, s.Status)).ShouldBe(
            [
                (active, "عبد الرحمن", CustomerAccountStatus.Active),
                (blocked, "سارة", CustomerAccountStatus.Blocked),
                (leaving, "أم كلثوم", CustomerAccountStatus.PendingDeletion),
                (nameless, string.Empty, CustomerAccountStatus.Active),
                (deleted, "عميل محذوف", CustomerAccountStatus.Deleted),
                (phoneAsName, string.Empty, CustomerAccountStatus.Active),
            ],
            ignoreOrder: true);
        (await directory.GetSummariesAsync([], Ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task CustomersOfDevices_AreThoseSeenSince()
    {
        var first = await factory.SignInCustomerAsync();
        var second = await factory.SignInCustomerAsync(deviceId: first.DeviceId);
        var alone = await factory.SignInCustomerAsync();
        var old = await factory.SignInCustomerAsync();
        var hashes = await factory.QueryAsync(
            $"SELECT customer_id, encode(device_id_hash, 'hex') FROM identity.customer_devices WHERE customer_id IN ('{first.CustomerId}', '{alone.CustomerId}', '{old.CustomerId}')",
            r => (Customer: r.GetGuid(0), Hash: r.GetString(1)));
        string HashOf(CustomerSession session) => hashes.Single(h => h.Customer == session.CustomerId).Hash;
        await factory.ExecuteAsync($"UPDATE identity.customer_devices SET last_seen_at = now() - interval '31 days' WHERE customer_id = '{old.CustomerId}'");

        await using var scope = factory.Services.CreateAsyncScope();
        var signals = scope.ServiceProvider.GetRequiredService<IDeviceSignals>();
        var seen = await signals.GetCustomersAsync([HashOf(first), HashOf(old), new string('0', 64), HashOf(first)], DateTimeOffset.UtcNow.AddDays(-30), Ct);

        seen.ShouldHaveSingleItem().Key.ShouldBe(HashOf(first)); // nobody else was asked for, and the other two were not seen
        seen[HashOf(first)].ShouldBe([first.CustomerId, second.CustomerId], ignoreOrder: true);
        (await signals.GetCustomersAsync([], DateTimeOffset.UnixEpoch, Ct)).ShouldBeEmpty();
    }
}
