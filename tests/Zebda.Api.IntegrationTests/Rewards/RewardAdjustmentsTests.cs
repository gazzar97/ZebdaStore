using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Abstractions;
using Zebda.Application.Rewards.Admin;
using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Rewards;

/// <summary>
/// P5 A4a AC 1 and 3–8 on PostgreSQL: adjustments through the endpoint, reversals and spends through
/// <see cref="Application.Rewards.Contracts.IRewardLedger"/>. "Ex" are the examples of the Task Spec; their result depends on what the
/// repository loads.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class RewardAdjustmentsTests(ZebdaApiFactory factory) : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = new(2027, 2, 1, 10, 0, 0, TimeSpan.Zero);

    private Guid _customer;
    private HttpClient _admin = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        factory.Clock.Freeze(Start);
        _customer = (await factory.SignInCompleteCustomerAsync()).CustomerId;
        _admin = await factory.SuperAdminClientAsync();
    }

    public async ValueTask DisposeAsync()
    {
        factory.Clock.Reset();
        await factory.ResetSettingsAsync();
    }

    /// <summary>Ex 1 and 2, and AC 8: the setting affects only credit added later.</summary>
    [Fact]
    public async Task Addition_ExpiresAfterTheSettingOfThatMoment()
    {
        var first = await AdjustOkAsync(1_000);
        (first.Long("amount"), first.Long("remaining"), Date(first, "expiresAt"), Date(first, "createdAt")).ShouldBe((1_000, 1_000, Start.AddDays(90), Start));
        (first.GetProperty("type").GetString(), first.GetProperty("state").GetString(), first.GetProperty("label").GetString(), first.GetProperty("reason").GetString(), first.GetProperty("adminFullName").GetString())
            .ShouldBe(("Adjustment", "Available", "تعديل من خدمة العملاء", "تعويض عن تأخير", "مسؤول تجربة"));
        first.GetProperty("orderId").ValueKind.ShouldBe(JsonValueKind.Null);
        (await _admin.SendJsonAsync(HttpMethod.Put, "/api/v1/admin/settings/rewards", new { defaultExpiryDays = 30 }, "\"0\"")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var second = await AdjustOkAsync(500);

        Date(second, "expiresAt").ShouldBe(Start.AddDays(30));
        var ledger = await _admin.AdminLedgerAsync(_customer);
        (ledger.Long("available"), ledger.Long("defaultExpiryDays")).ShouldBe((1_500, 30));
        Items(ledger).Select(i => (i.Long("amount"), Date(i, "expiresAt"))).ShouldBe([(500, Start.AddDays(30)), (1_000, Start.AddDays(90))], ignoreOrder: true);
        await factory.ShouldHoldLedgerInvariantsAsync(_customer);
    }

    /// <summary>Ex 3 and 11.</summary>
    [Theory]
    [InlineData(1_500, 500)]
    [InlineData(1_000, 0)]
    public async Task Addition_RepaysDebtFirst_AndTheOrderStillGivesItsCreditBack(long amount, long left)
    {
        var order = await CreateDebtAsync();

        (await AdjustOkAsync(amount)).Long("remaining").ShouldBe(left);

        (await factory.BalanceAsync(_customer)).ShouldBe(left);
        await factory.InLedgerAsync(l => l.RestoreSpendAsync(_customer, order, Ct));
        (await factory.BalanceAsync(_customer)).ShouldBe(left + 1_000);
        await factory.ShouldHoldLedgerInvariantsAsync(_customer);
    }

    [Fact]
    public async Task Ex5_Deduction_TakesTheEarliestExpiryFirst_WithOneAllocationPerLot()
    {
        var b = await factory.GiveCreditAsync(_customer, 500);
        var a = await factory.GiveCreditAsync(_customer, 1_000, days: 10);

        var item = await AdjustOkAsync(-1_200);

        (item.Long("amount"), item.GetProperty("remaining").ValueKind, item.GetProperty("expiresAt").ValueKind).ShouldBe((-1_200, JsonValueKind.Null, JsonValueKind.Null));
        (await factory.LotsAsync(_customer)).ShouldBe([(a, 0), (b, 300)]);
        (await factory.QueryAsync(
                $"SELECT l.source_id, a.amount FROM rewards.reward_spend_allocations a JOIN rewards.reward_ledger l ON l.id = a.lot_entry_id WHERE a.spend_entry_id = '{item.GetProperty("id").GetGuid()}'",
                r => (r.GetGuid(0), r.GetInt64(1))))
            .ShouldBe([(a, 1_000), (b, 200)], ignoreOrder: true);
        (await factory.BalanceAsync(_customer)).ShouldBe(300);
        await factory.ShouldHoldLedgerInvariantsAsync(_customer);
    }

    [Fact]
    public async Task Deduction_SetsUpdatedAtOfTheBalance()
    {
        await factory.GiveCreditAsync(_customer, 1_000);
        factory.Clock.Advance(TimeSpan.FromMinutes(5));

        await AdjustOkAsync(-100);

        (await factory.QueryAsync($"SELECT updated_at FROM rewards.reward_balances WHERE customer_id = '{_customer}'", r => r.GetFieldValue<DateTimeOffset>(0)))
            .ShouldBe([Start.AddMinutes(5)]);
    }

    /// <summary>Without the id as second sort key, rows of the same moment could repeat or be missing between two pages.</summary>
    [Fact]
    public async Task Ledger_RowsOfTheSameMoment_AreSplitOverPagesByTheirId()
    {
        await factory.ExecuteAsync(
            $"""
            INSERT INTO rewards.reward_ledger (id, customer_id, entry_type, amount, state, available_at, expires_at, remaining_amount, source_type, source_id, created_at)
            SELECT gen_random_uuid(), '{_customer}', 'Earned', n, 'Available', now(), '{Start.AddDays(9):O}', n, 'CampaignReward', gen_random_uuid(), '{Start:O}' FROM generate_series(1, 12) n;
            INSERT INTO rewards.reward_balances VALUES ('{_customer}', 78, 0, now());
            """);
        var expected = await factory.QueryAsync($"SELECT id FROM rewards.reward_ledger WHERE customer_id = '{_customer}' ORDER BY id DESC", r => r.GetGuid(0));

        var pages = new List<Guid>();
        for (var page = 1; page <= 4; page++)
        {
            pages.AddRange(Items(await _admin.AdminLedgerAsync(_customer, $"?page={page}&pageSize=3")).Select(i => i.GetProperty("id").GetGuid()));
        }

        pages.ShouldBe(expected);
    }

    /// <summary>Ex 6: more than the spendable credit, only a lot that expired without a job run, debt, or never any credit.</summary>
    [Theory]
    [InlineData("too much")]
    [InlineData("expired")]
    [InlineData("debt")]
    [InlineData("none")]
    public async Task Ex6_DeductionAboveTheSpendableCredit_Is409_AndWritesNothing(string situation)
    {
        var amount = -1L;
        switch (situation)
        {
            case "too much":
                await factory.GiveCreditAsync(_customer, 800);
                amount = -801;
                break;
            case "expired":
                await factory.GiveCreditAsync(_customer, 800, days: 1);
                await AdvanceAsync(1);
                break;
            case "debt":
                await CreateDebtAsync();
                break;
        }

        var before = await factory.CreditSnapshotAsync(_customer);

        var problem = await (await _admin.AdjustAsync(_customer, amount)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "rewards.insufficient_balance");

        problem.GetProperty("title").GetString().ShouldBe("رصيد العميل لا يكفي لهذا الخصم");
        (await factory.CreditSnapshotAsync(_customer)).ShouldBe(before);
        (await AuditsAsync()).ShouldBeEmpty();
    }

    /// <summary>Ex 7 and 8: without the deduction in what a reversal loads, B would lose the credit a second time.</summary>
    [Theory]
    [InlineData(1_000, 0)]
    [InlineData(400, -600)]
    public async Task Ex7And8_AReversal_NeverTakesWhatWasDeducted(long deducted, long reversed)
    {
        var a = await factory.GiveCreditAsync(_customer, 1_000, days: 30);
        var b = await factory.GiveCreditAsync(_customer, 500);
        await AdjustOkAsync(-deducted);

        await factory.ReverseCreditAsync(a);

        (await factory.CreditRowsAsync(_customer)).ShouldContain(("Reversed", reversed));
        (await factory.LotsAsync(_customer)).ShouldBe([(a, 0), (b, 500)]);
        (await factory.BalanceAsync(_customer)).ShouldBe(500);
        await factory.ShouldHoldLedgerInvariantsAsync(_customer);
    }

    /// <summary>The deduction is found on a lot that was restored from A, not on A's own.</summary>
    [Fact]
    public async Task Ex9_AReversal_NeverTakesWhatWasDeductedFromRestoredCredit()
    {
        var a = await factory.GiveCreditAsync(_customer, 1_000, days: 30);
        var order = Guid.CreateVersion7();
        await SpendAsync(order, 1_000);
        await factory.InLedgerAsync(l => l.RestoreSpendAsync(_customer, order, Ct));
        var b = await factory.GiveCreditAsync(_customer, 500);
        await AdjustOkAsync(-1_000);

        await factory.ReverseCreditAsync(a);

        (await factory.CreditRowsAsync(_customer)).ShouldContain(("Reversed", 0));
        (await factory.LotsAsync(_customer)).ShouldBe([(a, 0), (order, 0), (b, 500)], ignoreOrder: true);
        (await factory.BalanceAsync(_customer)).ShouldBe(500);
        await factory.ShouldHoldLedgerInvariantsAsync(_customer);
    }

    /// <summary>Ex 10: an addition can be the origin of restored credit.</summary>
    [Fact]
    public async Task Ex10_AnAdditionSpentAndRestoredAfterItsExpiry_LastsSevenDays()
    {
        var added = await AdjustOkAsync(1_000);
        await AdvanceAsync(85);
        var order = Guid.CreateVersion7();
        await SpendAsync(order, 1_000);
        await AdvanceAsync(15);

        await factory.InLedgerAsync(l => l.RestoreSpendAsync(_customer, order, Ct));

        (await factory.QueryAsync(
                $"SELECT amount, remaining_amount, origin_entry_id, expires_at FROM rewards.reward_ledger WHERE source_id = '{order}' AND entry_type = 'SpendReversed'",
                r => (r.GetInt64(0), r.GetInt64(1), r.GetGuid(2), r.GetFieldValue<DateTimeOffset>(3))))
            .ShouldBe([(1_000, 1_000, added.GetProperty("id").GetGuid(), Start.AddDays(107))]);
        await factory.ShouldHoldLedgerInvariantsAsync(_customer);
    }

    // AC 3
    [Theory]
    [InlineData(1_000)]
    [InlineData(-300)]
    public async Task SameKey_IsAppliedOnce_AlsoAfterTheIdempotencyRowIsGone(long amount)
    {
        await factory.GiveCreditAsync(_customer, 700);
        var key = Guid.NewGuid();
        var first = await AdjustOkAsync(amount, key: key);
        var snapshot = await factory.CreditSnapshotAsync(_customer);

        JsonElement.DeepEquals(await AdjustOkAsync(amount, key: key), first).ShouldBeTrue();

        factory.Clock.Advance(TimeSpan.FromMinutes(5)); // Another moment and another setting must not change the answer.
        await _admin.SendJsonAsync(HttpMethod.Put, "/api/v1/admin/settings/rewards", new { defaultExpiryDays = 5 }, "\"0\"");
        await ForgetKeyAsync(key);
        JsonElement.DeepEquals(await AdjustOkAsync(amount, key: key), first).ShouldBeTrue();

        (await factory.CreditSnapshotAsync(_customer)).ShouldBe(snapshot);
        (await AuditsAsync()).Count.ShouldBe(1);
    }

    /// <summary>Real parallel requests: the middleware answers "in progress" to those it can stop.</summary>
    [Fact]
    public async Task SameKeyFiveTimesInParallel_IsAppliedOnce()
    {
        var key = Guid.NewGuid();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => _admin.AdjustAsync(_customer, 1_000, key: key)));

        var created = responses.Where(r => r.StatusCode == HttpStatusCode.Created).ToList();
        created.ShouldNotBeEmpty();
        var items = await Task.WhenAll(created.Select(r => r.JsonAsync()));
        items.ShouldAllBe(i => JsonElement.DeepEquals(i, items[0]));
        foreach (var other in responses.Except(created))
        {
            await other.ShouldBeProblemAsync(HttpStatusCode.Conflict, "common.idempotency_in_progress");
        }

        (await factory.BalanceAsync(_customer)).ShouldBe(1_000);
        (await AuditsAsync()).Count.ShouldBe(1);
    }

    /// <summary>The same without the middleware, as when its row timed out: the ledger alone must keep the credit from being added twice.</summary>
    [Theory]
    [InlineData(1_000)]
    [InlineData(-1_000)]
    public async Task SameKeyFiveTimesInParallel_PastTheMiddleware_IsAppliedOnce(long amount)
    {
        await using var host = AdminHost();
        for (var round = 0; round < 5; round++)
        {
            _customer = (await factory.SignInCustomerAsync()).CustomerId;
            await factory.GiveCreditAsync(_customer, 2_500);
            var key = Guid.CreateVersion7();

            var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => HandleAsync(host, _customer, key, amount)));

            results.Select(r => r.Value).Distinct().ShouldHaveSingleItem();
            (await factory.BalanceAsync(_customer)).ShouldBe(2_500 + amount);
            (await AuditsAsync()).Count.ShouldBe(1);
            await factory.ShouldHoldLedgerInvariantsAsync(_customer);
        }
    }

    /// <summary>Two customers have different locks; the unique index decides and the loser gets the documented answer.</summary>
    [Fact]
    public async Task SameKeyForTwoCustomersInParallel_IsAppliedToOne_AndTheOtherIs422()
    {
        await using var host = AdminHost();
        for (var round = 0; round < 5; round++)
        {
            var customers = new[] { (await factory.SignInCustomerAsync()).CustomerId, (await factory.SignInCustomerAsync()).CustomerId };
            var key = Guid.CreateVersion7();

            var results = await Task.WhenAll(customers.Select(c => HandleAsync(host, c, key, 1_000)));

            results.Where(r => r.IsFailure).ShouldHaveSingleItem().Error.Code.ShouldBe("common.idempotency_key_reused");
            (await factory.QueryAsync($"SELECT count(*) FROM rewards.reward_ledger WHERE source_id = '{key}'", r => r.GetInt64(0))).ShouldBe([1]);
        }
    }

    [Theory]
    [InlineData("amount")]
    [InlineData("reason")]
    [InlineData("customer")]
    [InlineData("customer without credit, deduction")]
    [InlineData("admin")]
    public async Task SameKeyWithAnotherRequest_AfterTheIdempotencyRowIsGone_Is422(string changed)
    {
        await factory.GiveCreditAsync(_customer, 700);
        var isDeduction = changed.EndsWith("deduction", StringComparison.Ordinal);
        var amount = isDeduction ? -100 : 1_000;
        var key = Guid.NewGuid();
        await AdjustOkAsync(amount, key: key);
        await ForgetKeyAsync(key);
        var before = await factory.CreditSnapshotAsync(_customer);
        var other = (await factory.SignInCustomerAsync()).CustomerId;

        var response = changed switch
        {
            "amount" => await _admin.AdjustAsync(_customer, 1_001, key: key),
            "reason" => await _admin.AdjustAsync(_customer, 1_000, "سبب آخر", key),
            "admin" => await (await factory.SuperAdminClientAsync()).AdjustAsync(_customer, 1_000, key: key),
            _ => await _admin.AdjustAsync(other, amount, key: key),
        };

        await response.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "common.idempotency_key_reused");
        (await factory.CreditSnapshotAsync(_customer)).ShouldBe(before);
        (await factory.CreditSnapshotAsync(other)).ShouldBeEmpty();
        (await AuditsAsync()).Count.ShouldBe(1);
    }

    // AC 4
    [Fact]
    public async Task LedgerRowBalanceAndAuditRow_AreOneTransaction()
    {
        var item = await AdjustOkAsync(1_000, "  تعويض عن تأخير  ");

        var id = item.GetProperty("id").GetGuid();
        var (action, entityType, entityId, before, after, admin) = (await AuditsAsync()).ShouldHaveSingleItem();
        (action, entityType, entityId, before).ShouldBe(("reward_adjustment.create", "reward_adjustment", id.ToString(), null));
        var json = JsonDocument.Parse(after).RootElement;
        json.EnumerateObject().Select(p => p.Name).ShouldBe(["customerId", "amount", "reason", "expiresAt"], ignoreOrder: true);
        (json.GetProperty("customerId").GetGuid(), json.Long("amount"), json.GetProperty("reason").GetString(), Date(json, "expiresAt"))
            .ShouldBe((_customer, 1_000, "تعويض عن تأخير", Start.AddDays(90)));
        (await factory.QueryAsync($"SELECT created_by_admin_id, reason FROM rewards.reward_ledger WHERE id = '{id}'", r => (r.GetGuid(0), r.GetString(1))))
            .ShouldBe([(admin, "تعويض عن تأخير")]);
        (await factory.QueryAsync(
                $"""
                SELECT count(DISTINCT x) FROM (
                    SELECT xmin::text AS x FROM rewards.reward_ledger WHERE id = '{id}'
                    UNION ALL SELECT xmin::text FROM rewards.reward_balances WHERE customer_id = '{_customer}'
                    UNION ALL SELECT xmin::text FROM platform.audit_logs WHERE entity_id = '{id}') t
                """,
                r => r.GetInt64(0)))
            .ShouldBe([1]);
    }

    [Fact]
    public async Task WhenTheAuditRowCannotBeSaved_NothingIs_AndTheSameKeyWorksLater()
    {
        await factory.GiveCreditAsync(_customer, 700);
        var before = await factory.CreditSnapshotAsync(_customer);
        var key = Guid.NewGuid();
        await factory.ExecuteAsync("ALTER TABLE platform.audit_logs ADD CONSTRAINT ck_test CHECK (action <> 'reward_adjustment.create') NOT VALID");
        try
        {
            (await _admin.AdjustAsync(_customer, -300, key: key)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        }
        finally
        {
            await factory.ExecuteAsync("ALTER TABLE platform.audit_logs DROP CONSTRAINT ck_test");
        }

        (await factory.CreditSnapshotAsync(_customer)).ShouldBe(before);
        await AdjustOkAsync(-300, key: key);
        (await factory.BalanceAsync(_customer)).ShouldBe(400);
    }

    // AC 5
    [Fact]
    public async Task ParallelDeductions_NeverTakeMoreThanTheCredit()
    {
        for (var round = 0; round < 10; round++)
        {
            _customer = (await factory.SignInCustomerAsync()).CustomerId;
            await factory.GiveCreditAsync(_customer, 1_000);

            var responses = await Task.WhenAll(_admin.AdjustAsync(_customer, -600), _admin.AdjustAsync(_customer, -600));

            responses.Select(r => r.StatusCode).ShouldBe([HttpStatusCode.Created, HttpStatusCode.Conflict], ignoreOrder: true);
            (await factory.BalanceAsync(_customer)).ShouldBe(400);
            await factory.ShouldHoldLedgerInvariantsAsync(_customer);
        }
    }

    [Fact]
    public async Task ParallelDeductionAndCheckout_NeverBothUseTheCredit()
    {
        factory.Clock.Reset();
        _admin = await factory.SuperAdminClientAsync();
        var variantId = await _admin.NewVariantAsync(stock: 100);
        for (var round = 0; round < 8; round++)
        {
            var buyer = await factory.NewBuyerAsync();
            await factory.GiveCreditAsync(buyer.CustomerId, 1_000);
            await buyer.Client.SetItemOkAsync(variantId, 2);

            var checkout = buyer.PlaceOrderAsync(21_500);
            var deduction = _admin.AdjustAsync(buyer.CustomerId, -1_000);
            await Task.WhenAll(checkout, deduction);

            if ((await checkout).StatusCode == HttpStatusCode.Created)
            {
                await (await deduction).ShouldBeProblemAsync(HttpStatusCode.Conflict, "rewards.insufficient_balance");
            }
            else
            {
                (await deduction).StatusCode.ShouldBe(HttpStatusCode.Created);
                await (await checkout).ShouldBeProblemAsync(HttpStatusCode.Conflict, "checkout.price_changed");
            }

            (await factory.BalanceAsync(buyer.CustomerId)).ShouldBe(0);
            await factory.ShouldHoldCreditInvariantsAsync(buyer.CustomerId);
        }
    }

    // AC 6, with a body that would be accepted.
    [Theory]
    [InlineData("SuperAdmin", HttpStatusCode.Created, HttpStatusCode.OK)]
    [InlineData("MarketingManager", HttpStatusCode.Created, HttpStatusCode.OK)]
    [InlineData("OrdersManager", HttpStatusCode.Forbidden, HttpStatusCode.OK)]
    [InlineData("CatalogManager", HttpStatusCode.Forbidden, HttpStatusCode.Forbidden)]
    public async Task Roles_AdjustAndRead(string role, HttpStatusCode adjust, HttpStatusCode read)
    {
        var client = await factory.AdminClientAsync(role);

        (await client.AdjustAsync(_customer, 1_000)).StatusCode.ShouldBe(adjust);
        (await client.GetAsync($"/api/v1/admin/customers/{_customer}/rewards/ledger", Ct)).StatusCode.ShouldBe(read);

        (await factory.CreditRowsAsync(_customer)).Count.ShouldBe(adjust == HttpStatusCode.Created ? 1 : 0);
    }

    [Fact]
    public async Task CustomerTokenAndAnonymous_Are401()
    {
        var session = await factory.SignInCompleteCustomerAsync();
        foreach (var client in new[] { factory.Client(session.AccessToken), factory.Client() })
        {
            await (await client.AdjustAsync(session.CustomerId, 1_000)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
        }

        (await factory.CreditRowsAsync(session.CustomerId)).ShouldBeEmpty();
    }

    // AC 7
    [Theory]
    [InlineData(0, "سبب مقبول", "amount")]
    [InlineData(100_001, "سبب مقبول", "amount")]
    [InlineData(-100_001, "سبب مقبول", "amount")]
    [InlineData(5, "ab", "reason")]
    [InlineData(5, "     ", "reason")]
    [InlineData(5, null, "reason")]
    [InlineData(5, "201", "reason")]
    [InlineData(5, "abc\0def", "reason")]
    public async Task InvalidRequest_Is400_OnTheField(long amount, string? reason, string field)
    {
        var problem = await (await _admin.AdjustAsync(_customer, amount, reason == "201" ? new string('س', 201) : reason))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");

        problem.GetProperty("errors").EnumerateObject().Select(e => e.Name).ShouldBe([field]);
        if (Math.Abs(amount) > RewardAdjustmentLimits.MaxAmount)
        {
            problem.GetProperty("errors").GetProperty(field).EnumerateArray().Select(m => m.GetString()).ShouldBe(["المبلغ يجب ألا يزيد عن 1,000 جنيه"]);
        }

        (await factory.CreditRowsAsync(_customer)).ShouldBeEmpty();
    }

    [Fact]
    public async Task TheLimitItself_IsAccepted_InBothDirections()
    {
        await AdjustOkAsync(RewardAdjustmentLimits.MaxAmount);
        await AdjustOkAsync(-RewardAdjustmentLimits.MaxAmount);

        (await factory.BalanceAsync(_customer)).ShouldBe(0);
    }

    /// <summary>D-078: a correction above the limit is made in several steps, each a request of its own.</summary>
    [Fact]
    public async Task ADebtAboveTheLimit_IsClearedInSteps()
    {
        await CreateDebtAsync(250_000);

        var balances = new List<long>();
        foreach (var amount in new[] { 100_000, 100_000, 50_000 })
        {
            (await AdjustOkAsync(amount)).Long("remaining").ShouldBe(0);
            balances.Add(await factory.BalanceAsync(_customer));
        }

        balances.ShouldBe([-150_000, -50_000, 0]);
        (await factory.QueryAsync(
                $"SELECT amount, source_id FROM rewards.reward_ledger WHERE customer_id = '{_customer}' AND entry_type = 'Adjustment'",
                r => (Amount: r.GetInt64(0), Key: r.GetGuid(1))))
            .DistinctBy(r => r.Key).Select(r => r.Amount).ShouldBe([100_000, 100_000, 50_000], ignoreOrder: true);
        await factory.ShouldHoldLedgerInvariantsAsync(_customer);
    }

    [Fact]
    public async Task UnknownCustomer_Is404_AndABlockedOneCanBeAdjusted()
    {
        var unknown = Guid.CreateVersion7();
        await (await _admin.AdjustAsync(unknown, 1_000)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        await (await _admin.GetAsync($"/api/v1/admin/customers/{unknown}/rewards/ledger", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        (await factory.CreditSnapshotAsync(unknown)).ShouldBeEmpty();

        await factory.SetCustomerStatusAsync(_customer, CustomerStatus.Blocked);
        await AdjustOkAsync(1_000);
    }

    // The admin ledger.
    [Fact]
    public async Task Ledger_WithoutCredit_IsZeroAndEmpty_AndBadPagingIs400()
    {
        await factory.GiveCreditAsync(Guid.CreateVersion7(), 9_999);

        var ledger = await _admin.AdminLedgerAsync(_customer);

        (ledger.Long("available"), ledger.Long("pending"), ledger.Long("defaultExpiryDays")).ShouldBe((0, 0, 90));
        var entries = ledger.GetProperty("entries");
        (entries.GetProperty("items").GetArrayLength(), entries.Long("page"), entries.Long("pageSize"), entries.Long("totalCount")).ShouldBe((0, 1, 20, 0));
        foreach (var query in new[] { "?page=0", "?pageSize=0", "?pageSize=101" })
        {
            await (await _admin.GetAsync($"/api/v1/admin/customers/{_customer}/rewards/ledger{query}", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        }
    }

    /// <summary>Debt is shown as such; credit that expired without a job run is not available, but the row still shows what was left.</summary>
    [Fact]
    public async Task Ledger_Available_IsNegativeInDebt_AndNeverCountsExpiredCredit()
    {
        await CreateDebtAsync();
        await factory.AddPendingCreditAsync(_customer, 70);
        var debt = await _admin.AdminLedgerAsync(_customer);
        (debt.Long("available"), debt.Long("pending")).ShouldBe((-1_000, 70));

        await AdjustOkAsync(1_300);
        await factory.GiveCreditAsync(_customer, 50, days: 95);
        await AdvanceAsync(91);

        var ledger = await _admin.AdminLedgerAsync(_customer);
        ledger.Long("available").ShouldBe(50);
        (await factory.BalanceAsync(_customer)).ShouldBe(350);
        Items(ledger).Single(i => i.Long("amount") == 1_300).Long("remaining").ShouldBe(300);
    }

    [Fact]
    public async Task Ledger_ListsEveryRow_NewestFirst_WithOrderReasonAndAdmin()
    {
        factory.Clock.Reset();
        _admin = await factory.SuperAdminClientAsync();
        var variantId = await _admin.NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        _customer = buyer.CustomerId;
        var a = await factory.GiveCreditAsync(_customer, 1_000);
        var placed = await buyer.CheckoutAsync(variantId);
        var (orderId, number) = (placed.GetProperty("orderId").GetGuid(), placed.GetProperty("orderNumber").GetString());
        (await buyer.Client.CustomerCancelAsync(orderId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await factory.DrainOutboxAsync();
        await AdjustOkAsync(-1_000, "خصم بالخطأ");
        await factory.ReverseCreditAsync(a); // Finds nothing to take.
        await factory.ExecuteAsync(
            $"UPDATE rewards.reward_ledger SET created_by_admin_id = gen_random_uuid() WHERE id = '{(await AdjustOkAsync(200, "تعويض")).GetProperty("id").GetGuid()}'");

        var items = Items(await _admin.AdminLedgerAsync(_customer, "?pageSize=4")).Concat(Items(await _admin.AdminLedgerAsync(_customer, "?page=2&pageSize=4"))).ToList();

        items.Select(i => (Text(i, "type"), i.Long("amount"), Text(i, "reason"), Text(i, "orderNumber"), Text(i, "adminFullName"))).ShouldBe(
        [
            ("Adjustment", 200, "تعويض", null, null), // This admin does not exist.
            ("Reversed", 0, null, null, null),
            ("Adjustment", -1_000, "خصم بالخطأ", null, "مسؤول تجربة"),
            ("SpendReversed", 1_000, null, number, null),
            ("Spent", -1_000, null, number, null),
            ("Earned", 1_000, null, null, null),
        ]);
        items.Select(i => i.GetProperty("remaining").ValueKind == JsonValueKind.Null ? (long?)null : i.Long("remaining")).ShouldBe([200, null, null, 0, null, 0]);
        items.Where(i => Text(i, "orderId") is not null).Select(i => i.GetProperty("orderId").GetGuid()).ShouldBe([orderId, orderId]);
        (await _admin.AdminLedgerAsync(_customer, "?page=3&pageSize=4")).GetProperty("entries").Long("totalCount").ShouldBe(6);
        await factory.ShouldHoldCreditInvariantsAsync(_customer);
    }

    /// <summary>Credit spent by an order and then reversed; returns the order.</summary>
    private async Task<Guid> CreateDebtAsync(long amount = 1_000)
    {
        var reward = await factory.GiveCreditAsync(_customer, amount);
        var order = Guid.CreateVersion7();
        await SpendAsync(order, amount);
        await factory.ReverseCreditAsync(reward);
        (await factory.BalanceAsync(_customer)).ShouldBe(-amount);
        return order;
    }

    private Task SpendAsync(Guid order, long amount) =>
        factory.InLedgerAsync(async l => (await l.TrySpendAsync(_customer, order, amount, Ct)).ShouldBeTrue());

    /// <summary>The admin signs in again: the token is too old by then.</summary>
    private async Task AdvanceAsync(int days)
    {
        factory.Clock.Advance(TimeSpan.FromDays(days));
        _admin = await factory.SuperAdminClientAsync();
    }

    private async Task<JsonElement> AdjustOkAsync(long amount, string reason = "تعويض عن تأخير", Guid? key = null)
    {
        var response = await _admin.AdjustAsync(_customer, amount, reason, key);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct) + factory.RecentErrors());
        return await response.JsonAsync();
    }

    private Task ForgetKeyAsync(Guid key) => factory.ExecuteAsync($"DELETE FROM platform.idempotency_keys WHERE key = '{key}'");

    private Task<List<(string Action, string EntityType, string EntityId, string? Before, string After, Guid Admin)>> AuditsAsync() => factory.QueryAsync(
        $"SELECT action, entity_type, entity_id, before::text, after::text, admin_user_id FROM platform.audit_logs WHERE entity_type = 'reward_adjustment' AND after->>'customerId' = '{_customer}'",
        r => (r.GetString(0), r.GetString(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), r.GetString(4), r.GetGuid(5)));

    private static List<JsonElement> Items(JsonElement ledger) => [.. ledger.GetProperty("entries").GetProperty("items").EnumerateArray()];

    private static DateTimeOffset Date(JsonElement json, string property) => json.GetProperty(property).GetDateTimeOffset();

    private static string? Text(JsonElement json, string property) => json.GetProperty(property).GetString();

    /// <summary>The application with one admin as the caller of every handler.</summary>
    private WebApplicationFactory<Program> AdminHost() =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddScoped<ICurrentActor, SomeAdmin>()));

    private static async Task<Result<AdminRewardLedgerItem>> HandleAsync(WebApplicationFactory<Program> host, Guid customer, Guid key, long amount)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ICommandHandler<AdjustRewardsCommand, Result<AdminRewardLedgerItem>>>()
            .HandleAsync(new AdjustRewardsCommand(customer, key, new AdjustRewardsRequest(amount, "سبب")), Ct);
    }

    private sealed class SomeAdmin : ICurrentActor
    {
        private static readonly Guid AdminId = Guid.CreateVersion7();

        public ActorKind Kind => ActorKind.Admin;

        public Guid? Id => AdminId;

        public string? Ip => null;

        public string? UserAgent => null;

        public bool HasPermission(string permission) => true;
    }
}
