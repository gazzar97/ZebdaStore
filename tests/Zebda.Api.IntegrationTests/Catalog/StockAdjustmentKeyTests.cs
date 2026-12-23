using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Admin;
using Zebda.Domain.Catalog;
using Zebda.Domain.Common;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>P5 A5 AC 1–6 and 9: a stock adjustment is applied once for its key, whatever happened to the first answer.</summary>
[Collection(ApiCollection.Name)]
public sealed class StockAdjustmentKeyTests(ZebdaApiFactory factory) : IAsyncLifetime
{
    private readonly Guid _key = Guid.NewGuid();
    private readonly Once _once = new();
    private HttpClient _admin = null!;
    private Guid _variant;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _admin = await factory.SuperAdminClientAsync();
        _variant = await _admin.NewVariantAsync(stock: 7);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>The stock and how many movements there are, without the one of the set-up; the sum of all always equals the stock.</summary>
    private async Task<(int Stock, long Adjustments)> StockAsync(Guid? variant = null)
    {
        var (stock, movements, sum) = (await factory.QueryAsync(
            $"""
            SELECT v.stock_qty, count(m.id), coalesce(sum(m.delta), 0) FROM catalog.product_variants v
            LEFT JOIN catalog.stock_movements m ON m.variant_id = v.id WHERE v.id = '{variant ?? _variant}' GROUP BY v.stock_qty
            """,
            r => (r.GetInt32(0), r.GetInt64(1), r.GetInt64(2)))).Single();
        sum.ShouldBe(stock);
        return (stock, movements - 1);
    }

    private async Task<Guid> AppliedIdAsync() =>
        (await factory.QueryAsync($"SELECT id FROM catalog.stock_movements WHERE idempotency_key = '{_key}'", r => r.GetGuid(0))).ShouldHaveSingleItem();

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    private static (int StockQty, int StockAfter, Guid Id) Answer(JsonElement body) =>
        (body.GetProperty("stockQty").GetInt32(), body.GetProperty("movement").GetProperty("stockAfter").GetInt32(), body.GetProperty("movement").GetProperty("id").GetGuid());

    /// <summary>AC 1, 2 and 4. The deduction leaves less than it took, so checking the stock first would refuse its repeat.</summary>
    [Theory]
    [InlineData(24, "Restock", 31)]
    [InlineData(-5, "Damaged", 2)]
    public async Task ACommitThatReportsAnError_IsNotAppliedAgainByTheRepeat(int delta, string reason, int after)
    {
        await using var host = factory.HostWith(s => s.Decorate<IUnitOfWork>((_, inner) => new CommitThenFailOnce(inner, _once)));
        var client = host.SameUser(_admin);

        (await client.AdjustStockAsync(_variant, delta, reason, key: _key)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        _once.Used.ShouldBeTrue();
        var applied = await AppliedIdAsync();
        var repeat = await OkAsync(await client.AdjustStockAsync(_variant, delta, reason, key: _key));

        Answer(repeat).ShouldBe((after, after, applied));
        repeat.GetProperty("movement").GetProperty("adminFullName").GetString().ShouldNotBeNullOrWhiteSpace();
        (await StockAsync()).ShouldBe((after, 1L));

        // Another adjustment in between, also without the stored answer: still the first movement, not the stock of now.
        await OkAsync(await _admin.AdjustStockAsync(_variant, 10, "Restock"));
        await factory.ForgetKeyAsync(_key);
        JsonElement.DeepEquals(await OkAsync(await client.AdjustStockAsync(_variant, delta, reason, key: _key)), repeat).ShouldBeTrue();
        (await StockAsync()).ShouldBe((after + 10, 2L));
    }

    /// <summary>AC 4: the other adjustment comes before the first repeat.</summary>
    [Fact]
    public async Task ARepeat_AnswersWithItsOwnMovement_WhenTheStockHasChangedSince()
    {
        await using var host = factory.HostWith(s => s.Decorate<IUnitOfWork>((_, inner) => new CommitThenFailOnce(inner, _once)));
        var client = host.SameUser(_admin);
        (await client.AdjustStockAsync(_variant, 24, "Restock", key: _key)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var applied = await AppliedIdAsync();
        await OkAsync(await _admin.AdjustStockAsync(_variant, 10, "Restock"));

        Answer(await OkAsync(await client.AdjustStockAsync(_variant, 24, "Restock", key: _key))).ShouldBe((31, 31, applied));

        (await StockAsync()).ShouldBe((41, 2L));
    }

    /// <summary>AC 3.</summary>
    [Fact]
    public async Task AnAnswerThatCouldNotBeStored_IsInProgressFor120Seconds_ThenTheRepeatGetsTheMovement()
    {
        await using var host = factory.HostWith(s => s.Decorate<IIdempotencyStore>((_, inner) => new CompleteFailsOnce(inner, _once)));
        var client = host.SameUser(_admin);

        (await client.AdjustStockAsync(_variant, 24, "Restock", key: _key)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        await (await client.AdjustStockAsync(_variant, 24, "Restock", key: _key)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "common.idempotency_in_progress");
        await factory.ExecuteAsync($"UPDATE platform.idempotency_keys SET created_at = created_at - interval '121 seconds' WHERE key = '{_key}'");

        Answer(await OkAsync(await client.AdjustStockAsync(_variant, 24, "Restock", key: _key))).ShouldBe((31, 31, await AppliedIdAsync()));

        (await StockAsync()).ShouldBe((31, 1L));
    }

    /// <summary>AC 5 and rule 5; "same" is the request with spaces around the note.</summary>
    [Theory]
    [InlineData("same")]
    [InlineData("delta")]
    [InlineData("reason")]
    [InlineData("note")]
    [InlineData("no note")]
    [InlineData("variant")]
    [InlineData("admin")]
    public async Task WithoutTheMiddlewaresRow_TheKeyBelongsToOneRequest(string changed)
    {
        var first = await OkAsync(await _admin.AdjustStockAsync(_variant, 3, "Correction", "جرد", _key));
        await factory.ForgetKeyAsync(_key);
        var other = await _admin.NewVariantAsync(stock: 7);

        var response = changed switch
        {
            "same" => await _admin.AdjustStockAsync(_variant, 3, "Correction", " جرد ", _key),
            "delta" => await _admin.AdjustStockAsync(_variant, 4, "Correction", "جرد", _key),
            "reason" => await _admin.AdjustStockAsync(_variant, 3, "Restock", "جرد", _key),
            "note" => await _admin.AdjustStockAsync(_variant, 3, "Correction", "جرد آخر", _key),
            "no note" => await _admin.AdjustStockAsync(_variant, 3, "Correction", null, _key),
            "variant" => await _admin.AdjustStockAsync(other, 3, "Correction", "جرد", _key),
            _ => await (await factory.SuperAdminClientAsync()).AdjustStockAsync(_variant, 3, "Correction", "جرد", _key),
        };

        if (changed == "same")
        {
            JsonElement.DeepEquals(await OkAsync(response), first).ShouldBeTrue();
        }
        else
        {
            await response.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "common.idempotency_key_reused");
        }

        (await StockAsync()).ShouldBe((10, 1L));
        (await StockAsync(other)).ShouldBe((7, 0L));
    }

    /// <summary>
    /// AC 6: both calls wait for a lock this test holds, so the second one starts before the first has written its row and must still find it.
    /// </summary>
    [Fact]
    public async Task TwoCallsAtOnce_ForOneVariant_ApplyOnce_AndAnswerTheSame()
    {
        await using var host = AdminHost();
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync(Ct);
        await RunAsync(connection, $"SELECT 1 FROM catalog.product_variants WHERE id = '{_variant}' FOR NO KEY UPDATE");
        var calls = Enumerable.Range(0, 2).Select(_ => HandleAsync(host, _variant, -5)).ToList();
        await WaitForLockWaitersAsync(2, "FOR NO KEY UPDATE");

        await transaction.CommitAsync(Ct);
        var results = await Task.WhenAll(calls);

        results.Select(r => r.Value).Distinct().ShouldHaveSingleItem().StockQty.ShouldBe(2);
        (await StockAsync()).ShouldBe((2, 1L));
    }

    /// <summary>AC 6: the other variant's row is written but not yet visible, so only the unique index can notice it.</summary>
    [Fact]
    public async Task TwoCallsAtOnce_ForTwoVariants_TheIndexRefusesTheSecond_AndItsStockStays()
    {
        await using var host = AdminHost();
        var other = await _admin.NewVariantAsync(stock: 7);
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync(Ct);
        await RunAsync(
            connection,
            $"""
            UPDATE catalog.product_variants SET stock_qty = 10 WHERE id = '{other}';
            INSERT INTO catalog.stock_movements (id, variant_id, delta, reason, stock_after, created_at, idempotency_key)
            VALUES (gen_random_uuid(), '{other}', 3, 'Restock', 10, now(), '{_key}')
            """);
        var call = HandleAsync(host, _variant, 3);
        await WaitForLockWaitersAsync(1, "INSERT INTO catalog.stock_movements");

        await transaction.CommitAsync(Ct);

        (await call).Error.ShouldBe(CatalogErrors.IdempotencyKeyReused);
        (await StockAsync()).ShouldBe((7, 0L));
        (await StockAsync(other)).ShouldBe((10, 1L));
    }

    /// <summary>AC 6 without steering: whichever comes first.</summary>
    [Fact]
    public async Task TwoCallsAtOnce_ForTwoVariants_OneIsApplied()
    {
        await using var host = AdminHost();
        var other = await _admin.NewVariantAsync(stock: 7);

        var results = await Task.WhenAll(HandleAsync(host, _variant, 3), HandleAsync(host, other, 3));

        results.Where(r => r.IsFailure).ShouldHaveSingleItem().Error.ShouldBe(CatalogErrors.IdempotencyKeyReused);
        ((await StockAsync()).Stock + (await StockAsync(other)).Stock).ShouldBe(17);
        await AppliedIdAsync();
    }

    /// <summary>AC 9 and rule 8.</summary>
    [Fact]
    public async Task OnlyAdjustmentsKeepAKey_AndItIsNeitherShownNorLogged()
    {
        var buyer = await factory.NewBuyerAsync();
        var order = await buyer.CheckoutIdAsync(_variant, 2);
        (await _admin.AdminCancelAsync(order)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await factory.DrainOutboxAsync();
        var marker = factory.Logs.Events.Count;

        var response = await _admin.AdjustStockAsync(_variant, 1, "Correction", key: _key);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var list = await (await _admin.GetAsync($"/api/v1/admin/variants/{_variant}/stock-movements", Ct)).Content.ReadAsStringAsync(Ct);
        (await response.Content.ReadAsStringAsync(Ct) + list).ShouldNotContain(_key.ToString());
        factory.Logs.Events.Skip(marker).ShouldAllBe(e =>
            !e.RenderMessage().Contains(_key.ToString()) && !e.Properties.Values.Any(p => p.ToString().Contains(_key.ToString())));
        (await factory.QueryAsync(
                $"SELECT reason, idempotency_key FROM catalog.stock_movements WHERE variant_id = '{_variant}' AND (reason <> 'Restock')",
                r => (r.GetString(0), r.IsDBNull(1) ? (Guid?)null : r.GetGuid(1))))
            .ShouldBe([("OrderPlaced", null), ("OrderCancelled", null), ("Correction", _key)], ignoreOrder: true);
        (await StockAsync()).ShouldBe((8, 3L));
    }

    private WebApplicationFactory<Program> AdminHost() => factory.HostWith(s => s.AddScoped<ICurrentActor, SomeAdmin>());

    private async Task<Result<StockAdjustmentResponse>> HandleAsync(WebApplicationFactory<Program> host, Guid variant, int delta)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ICommandHandler<AdjustStockCommand, Result<StockAdjustmentResponse>>>()
            .HandleAsync(new AdjustStockCommand(variant, _key, new StockAdjustmentRequest(delta, StockMovementReason.Correction)), Ct);
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Ct);
        return connection;
    }

    private static async Task RunAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Ct);
    }

    /// <summary>Until that many statements containing <paramref name="statement"/> wait for a lock; no other test runs at the same time.</summary>
    private async Task WaitForLockWaitersAsync(int count, string statement)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var waiting = (await factory.QueryAsync(
                $"SELECT count(*) FROM pg_stat_activity WHERE wait_event_type = 'Lock' AND query LIKE '%{statement}%' AND pid <> pg_backend_pid()", r => r.GetInt64(0))).Single();
            if (waiting >= count)
            {
                return;
            }

            await Task.Delay(50, Ct);
        }

        throw new TimeoutException($"{count} statement(s) waiting for a lock were expected.");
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
