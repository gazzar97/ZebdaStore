using System.Net;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Identity.Contracts;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 17: the stock ledger through <c>POST /admin/variants/{id}/stock-adjustments</c>.</summary>
[Collection(ApiCollection.Name)]
public class StockAdjustmentTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Guid> VariantAsync(HttpClient admin, int stock = 0) =>
        await admin.CreateVariantAsync(await admin.CreateProductAsync(await admin.CreateCategoryIdAsync()), stock: stock);

    private async Task<(int StockQty, long Movements, long DeltaSum)> LedgerAsync(Guid variantId) =>
        (await factory.QueryAsync(
            $"""
            select v.stock_qty, count(m.id), coalesce(sum(m.delta), 0)
            from catalog.product_variants v left join catalog.stock_movements m on m.variant_id = v.id
            where v.id = '{variantId}' group by v.stock_qty
            """,
            r => (r.GetInt32(0), r.GetInt64(1), r.GetInt64(2))))[0];

    [Fact]
    public async Task Restock_RecordsAMovement_AndReplaysWithTheSameKey()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await VariantAsync(admin);
        var key = Guid.NewGuid();

        var response = await admin.AdjustStockAsync(variantId, 24, "Restock", "شحنة جديدة", key);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var body = await response.JsonAsync();
        body.GetProperty("stockQty").GetInt32().ShouldBe(24);
        var movement = body.GetProperty("movement");
        movement.GetProperty("delta").GetInt32().ShouldBe(24);
        movement.GetProperty("stockAfter").GetInt32().ShouldBe(24);
        movement.GetProperty("reason").GetString().ShouldBe("Restock");
        movement.GetProperty("adminUserId").GetGuid().ShouldNotBe(Guid.Empty);

        var replay = await admin.AdjustStockAsync(variantId, 24, "Restock", "شحنة جديدة", key);
        replay.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await replay.JsonAsync()).GetProperty("movement").GetProperty("id").GetGuid().ShouldBe(movement.GetProperty("id").GetGuid());
        (await LedgerAsync(variantId)).ShouldBe((24, 1L, 24L));
    }

    /// <summary>P5 A4b AC 10: a 500 releases the key, so nothing may be saved when the admin's name cannot be read.</summary>
    [Fact]
    public async Task AFailedNameLookup_RepeatedWithTheSameKey_ChangesTheStockOnce()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await VariantAsync(admin, stock: 7);
        var failure = new FailOnce();
        await using var failing = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            var real = services.Single(d => d.ServiceType == typeof(IAdminUserDirectory));
            services.Remove(real);
            services.AddScoped<IAdminUserDirectory>(provider =>
                new FailingOnceDirectory((IAdminUserDirectory)ActivatorUtilities.CreateInstance(provider, real.ImplementationType!), failure));
        }));
        var client = failing.CreateClient();
        client.DefaultRequestHeaders.Authorization = admin.DefaultRequestHeaders.Authorization;
        var key = Guid.NewGuid();

        var first = await client.AdjustStockAsync(variantId, 24, "Restock", key: key);
        var repeat = await client.AdjustStockAsync(variantId, 24, "Restock", key: key);

        first.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        failure.Used.ShouldBeTrue();
        repeat.StatusCode.ShouldBe(HttpStatusCode.OK, await repeat.Content.ReadAsStringAsync(Ct));
        var body = await repeat.JsonAsync();
        body.GetProperty("stockQty").GetInt32().ShouldBe(31);
        body.GetProperty("movement").GetProperty("adminFullName").GetString().ShouldNotBeNullOrWhiteSpace();

        // Two movements: the stock of 7 from the set-up and one adjustment.
        (await LedgerAsync(variantId)).ShouldBe((31, 2L, 31L));
    }

    [Fact]
    public async Task MissingKey_WrongSign_AndMissingNote_AreRejected()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await VariantAsync(admin, stock: 31);

        await (await admin.SendJsonAsync(HttpMethod.Post, $"/api/v1/admin/variants/{variantId}/stock-adjustments", new { delta = 1, reason = "Restock" }))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.idempotency_key_missing");
        await (await admin.AdjustStockAsync(variantId, -100, "Damaged")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "catalog.stock_negative");
        foreach (var (delta, reason, note) in new[] { (-1, "Restock", (string?)null), (1, "Damaged", null), (0, "Correction", null), (2, "Other", null), (2, "Other", " ") })
        {
            await (await admin.AdjustStockAsync(variantId, delta, reason, note)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        }

        (await admin.AdjustStockAsync(variantId, -1, "Correction")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.AdjustStockAsync(variantId, 2, "Other", "جرد")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await LedgerAsync(variantId)).ShouldBe((32, 3L, 32L));
        await (await admin.AdjustStockAsync(Guid.NewGuid(), 1, "Restock")).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Fact]
    public async Task ParallelDecrements_NeverGoBelowZero()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await VariantAsync(admin, stock: 10);

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => admin.AdjustStockAsync(variantId, -1, "Damaged")));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(10);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(10);
        (await LedgerAsync(variantId)).ShouldBe((0, 11L, 0L));
    }

    [Fact]
    public async Task Movements_AreNewestFirst_WithTheAdminName()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await VariantAsync(admin, stock: 5);
        (await admin.AdjustStockAsync(variantId, -2, "Damaged")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var response = await admin.GetAsync($"/api/v1/admin/variants/{variantId}/stock-movements?pageSize=10", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.JsonAsync();
        body.GetProperty("totalCount").GetInt32().ShouldBe(2);
        var items = body.GetProperty("items").EnumerateArray().ToList();
        items.Select(i => i.GetProperty("reason").GetString()).ShouldBe(["Damaged", "Restock"]);
        items[0].GetProperty("stockAfter").GetInt32().ShouldBe(3);
        items[0].GetProperty("adminFullName").GetString().ShouldNotBeNullOrWhiteSpace();
        await (await admin.GetAsync($"/api/v1/admin/variants/{Guid.NewGuid()}/stock-movements", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Fact]
    public async Task OrdersManager_CanAdjust_MarketingCannot()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await VariantAsync(admin);

        (await (await factory.AdminClientAsync("OrdersManager")).AdjustStockAsync(variantId, 3, "Restock")).StatusCode.ShouldBe(HttpStatusCode.OK);
        await (await (await factory.AdminClientAsync("MarketingManager")).AdjustStockAsync(variantId, 3, "Restock"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "common.forbidden");
    }

    private sealed class FailOnce
    {
        private int _calls;

        public bool Used => _calls > 0;

        public bool Next() => Interlocked.Increment(ref _calls) == 1;
    }

    private sealed class FailingOnceDirectory(IAdminUserDirectory inner, FailOnce failure) : IAdminUserDirectory
    {
        public Task<IReadOnlyDictionary<Guid, AdminUserSummary>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
            failure.Next() ? throw new InvalidOperationException("The name lookup failed.") : inner.GetByIdsAsync(ids, cancellationToken);
    }
}
