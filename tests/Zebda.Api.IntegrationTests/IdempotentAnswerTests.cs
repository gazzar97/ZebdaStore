using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.Http.Idempotency;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Admin;
using Zebda.Application.Ordering;
using Zebda.Application.Rewards.Admin;
using Zebda.Domain.Common;

namespace Zebda.Api.IntegrationTests;

/// <summary>P5 A5 Part 2: the answer that is stored for a key is complete, also when nobody waits for it any more.</summary>
[Collection(ApiCollection.Name)]
public sealed class IdempotentAnswerTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>AC 7.</summary>
    [Fact]
    public async Task Stock_WhenTheClientLeavesAfterTheChange_TheRepeatGetsTheWholeAnswer()
    {
        var admin = await factory.SuperAdminClientAsync();
        var variant = await admin.NewVariantAsync(stock: 7);
        var key = Guid.NewGuid();

        var body = await LeaveThenRepeatAsync<AdjustStockCommand, Result<StockAdjustmentResponse>>(
            admin, client => client.AdjustStockAsync(variant, 24, "Restock", key: key), HttpStatusCode.OK);

        body.GetProperty("stockQty").GetInt32().ShouldBe(31);
        (await factory.QueryAsync($"SELECT id FROM catalog.stock_movements WHERE variant_id = '{variant}' AND delta = 24", r => r.GetGuid(0)))
            .ShouldBe([body.GetProperty("movement").GetProperty("id").GetGuid()]);
    }

    /// <summary>AC 7.</summary>
    [Fact]
    public async Task Checkout_WhenTheClientLeavesAfterTheOrder_TheRepeatGetsTheWholeAnswer()
    {
        var variant = await (await factory.SuperAdminClientAsync()).NewVariantAsync();
        var buyer = await factory.NewBuyerAsync();
        await buyer.Client.SetItemOkAsync(variant, 2);
        var total = (await buyer.Client.QuoteAsync()).Long("total");
        var key = Guid.NewGuid();

        var body = await LeaveThenRepeatAsync<PlaceOrderCommand, Result<PlaceOrderResponse>>(
            buyer.Client, client => client.PlaceOrderAsync(buyer.AddressId, total, key: key), HttpStatusCode.Created);

        body.Long("total").ShouldBe(total);
        (await factory.QueryAsync($"SELECT id, order_number FROM ordering.orders WHERE customer_id = '{buyer.CustomerId}'", r => (r.GetGuid(0), r.GetString(1))))
            .ShouldBe([(body.GetProperty("orderId").GetGuid(), body.GetProperty("orderNumber").GetString()!)]);
    }

    /// <summary>AC 7.</summary>
    [Fact]
    public async Task Credit_WhenTheClientLeavesAfterTheChange_TheRepeatGetsTheWholeAnswer()
    {
        var admin = await factory.SuperAdminClientAsync();
        var customer = (await factory.SignInCompleteCustomerAsync()).CustomerId;
        var key = Guid.NewGuid();

        var body = await LeaveThenRepeatAsync<AdjustRewardsCommand, Result<AdminRewardLedgerItem>>(
            admin, client => client.AdjustAsync(customer, 1_000, key: key), HttpStatusCode.Created);

        body.Long("amount").ShouldBe(1_000);
        body.GetProperty("adminFullName").GetString().ShouldNotBeNullOrWhiteSpace();
        (await factory.QueryAsync($"SELECT id FROM rewards.reward_ledger WHERE customer_id = '{customer}'", r => r.GetGuid(0))).ShouldBe([body.GetProperty("id").GetGuid()]);
    }

    /// <summary>The filter alone: the answer is written without the request's token, and everything after it has the token again.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RequestAborted_IsSuppressedOnlyWhileTheAnswerIsBuffered(bool fails)
    {
        using var aborted = new CancellationTokenSource();
        var store = new RecordingStore();
        var http = NewContext(store, aborted.Token);
        var body = http.Response.Body;
        CancellationToken? inHandler = null;
        var answer = new Answer(fails);

        async Task<object?> InvokeAsync() => await new IdempotencyFilter().InvokeAsync(EndpointFilterInvocationContext.Create(http), context =>
        {
            inHandler = context.HttpContext.RequestAborted;
            return ValueTask.FromResult<object?>(answer);
        });

        if (fails)
        {
            await Should.ThrowAsync<InvalidOperationException>(InvokeAsync);
        }
        else
        {
            await InvokeAsync();
        }

        inHandler.ShouldBe(aborted.Token);
        answer.WrittenWith.ShouldBe(CancellationToken.None);
        http.RequestAborted.ShouldBe(aborted.Token);
        http.Response.Body.ShouldBeSameAs(body);
        store.Calls.ShouldBe([fails ? "abandon" : "complete"]);
    }

    /// <summary>Runs the request until its handler is done, drops the client there, and repeats the request until its answer is stored.</summary>
    private async Task<JsonElement> LeaveThenRepeatAsync<TCommand, TResult>(HttpClient user, Func<HttpClient, Task<HttpResponseMessage>> send, HttpStatusCode expected)
    {
        var leave = new Once();
        await using var host = factory.HostWith(s => s.Decorate<ICommandHandler<TCommand, TResult>>((provider, inner) =>
            new AbortAfter<TCommand, TResult>(inner, provider.GetRequiredService<IHttpContextAccessor>(), leave)));
        var client = host.SameUser(user);

        await Should.ThrowAsync<Exception>(() => send(client));
        leave.Used.ShouldBeTrue();

        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (true)
        {
            var repeat = await send(client);
            var text = await repeat.Content.ReadAsStringAsync(Ct);
            if (repeat.StatusCode == HttpStatusCode.Conflict && text.Contains("common.idempotency_in_progress", StringComparison.Ordinal) && DateTime.UtcNow < deadline)
            {
                await Task.Delay(50, Ct);
                continue;
            }

            repeat.StatusCode.ShouldBe(expected, text);
            text.ShouldNotBeEmpty();
            return await repeat.JsonAsync();
        }
    }

    private static DefaultHttpContext NewContext(IIdempotencyStore store, CancellationToken aborted)
    {
        var http = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddSingleton(store).AddSingleton<ICurrentActor, Nobody>().BuildServiceProvider(),
            RequestAborted = aborted,
        };
        http.Request.Method = "POST";
        http.Request.Body = new MemoryStream("{}"u8.ToArray());
        http.Request.Headers[IdempotencyFilter.HeaderName] = Guid.NewGuid().ToString();
        http.Response.Body = new MemoryStream();
        return http;
    }

    private sealed class AbortAfter<TCommand, TResult>(ICommandHandler<TCommand, TResult> inner, IHttpContextAccessor http, Once leave) : ICommandHandler<TCommand, TResult>
    {
        public async Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken)
        {
            var result = await inner.HandleAsync(command, cancellationToken);
            if (leave.Next())
            {
                http.HttpContext!.Abort();
                while (!cancellationToken.IsCancellationRequested)
                {
                    await Task.Delay(10, CancellationToken.None);
                }
            }

            return result;
        }
    }

    private sealed class Answer(bool fails) : IResult
    {
        public CancellationToken? WrittenWith { get; private set; }

        public async Task ExecuteAsync(HttpContext httpContext)
        {
            WrittenWith = httpContext.RequestAborted;
            await httpContext.Response.Body.WriteAsync(Encoding.UTF8.GetBytes("{}"), httpContext.RequestAborted);
            if (fails)
            {
                throw new InvalidOperationException("The answer could not be written.");
            }
        }
    }

    private sealed class RecordingStore : IIdempotencyStore
    {
        public List<string> Calls { get; } = [];

        public Task<IdempotencyBeginResult> TryBeginAsync(string scope, string key, string requestHash, CancellationToken cancellationToken) =>
            Task.FromResult(new IdempotencyBeginResult(IdempotencyBeginStatus.Started, Token: DateTimeOffset.UnixEpoch));

        public Task CompleteAsync(string scope, string key, DateTimeOffset token, int responseStatus, string? responseBody, CancellationToken cancellationToken)
        {
            Calls.Add("complete");
            return Task.CompletedTask;
        }

        public Task AbandonAsync(string scope, string key, DateTimeOffset token, CancellationToken cancellationToken)
        {
            Calls.Add("abandon");
            return Task.CompletedTask;
        }
    }

    private sealed class Nobody : ICurrentActor
    {
        public ActorKind Kind => ActorKind.Anonymous;

        public Guid? Id => null;

        public string? Ip => null;

        public string? UserAgent => null;

        public bool HasPermission(string permission) => false;
    }
}
