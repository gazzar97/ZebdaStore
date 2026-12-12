using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Infrastructure.Platform;

namespace Zebda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class IdempotencyTests(ZebdaApiFactory factory)
{
    private const string Path = "/api/v1/test/idempotent";
    private const string Scope = "anonymous:POST /api/v1/test/idempotent";

    [Fact]
    public async Task MissingKey_Returns400()
    {
        var response = await factory.CreateClient().PostAsJsonAsync(Path, new { value = "a" }, TestContext.Current.CancellationToken);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.idempotency_key_missing");
    }

    [Fact]
    public async Task InvalidKey_Returns400()
    {
        var response = await SendAsync("not-a-uuid", """{"value":"a"}""");

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.idempotency_key_missing");
    }

    [Fact]
    public async Task SameKeyAndBody_ReplaysResponse_AndRunsHandlerOnce()
    {
        var key = Guid.NewGuid().ToString();
        var counter = factory.Services.GetRequiredService<IdempotencyCounter>();
        var before = counter.Count;

        var first = await SendAsync(key, """{"value":"زبدة"}""");
        var second = await SendAsync(key, """{"value":"زبدة"}""");

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        var firstBody = await ReadJsonAsync(first);
        var secondBody = await ReadJsonAsync(second);
        JsonElement.DeepEquals(firstBody, secondBody).ShouldBeTrue($"{firstBody} vs {secondBody}");
        firstBody.GetProperty("value").GetString().ShouldBe("زبدة");
        counter.Count.ShouldBe(before + 1);
    }

    [Fact]
    public async Task SameKeyDifferentBody_Returns422()
    {
        var key = Guid.NewGuid().ToString();

        (await SendAsync(key, """{"value":"a"}""")).StatusCode.ShouldBe(HttpStatusCode.Created);
        var reused = await SendAsync(key, """{"value":"b"}""");

        await reused.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "common.idempotency_key_reused");
    }

    [Fact]
    public async Task StoredRow_ExpiresAfter24Hours_AndHoldsResponse()
    {
        var key = Guid.NewGuid();
        await SendAsync(key.ToString(), """{"value":"stored"}""");

        await using var db = factory.CreateDbContext();
        var row = await db.IdempotencyKeys.AsNoTracking()
            .SingleAsync(r => r.Scope == Scope && r.Key == key.ToString("D"), TestContext.Current.CancellationToken);

        (row.ExpiresAt - row.CreatedAt).ShouldBe(TimeSpan.FromHours(24));
        row.ResponseStatus.ShouldBe(201);
        row.ResponseBody!.ShouldContain("stored");
        row.RequestHash.Length.ShouldBe(64);
    }

    [Fact]
    public async Task SameKeyWhileInProgress_Returns409()
    {
        var key = Guid.NewGuid().ToString("D");
        const string body = """{"value":"slow"}""";
        await using (var db = factory.CreateDbContext())
        {
            var now = DateTimeOffset.UtcNow;
            db.IdempotencyKeys.Add(new IdempotencyRecord
            {
                Scope = Scope,
                Key = key,
                RequestHash = Hash("POST", Path, body),
                CreatedAt = now,
                ExpiresAt = now.AddHours(24),
            });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var response = await SendAsync(key, body);

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "common.idempotency_in_progress");
    }

    [Theory]
    [InlineData(121, true)]
    [InlineData(119, false)]
    public async Task StaleInProgressRow_WithTheSameHash_IsTakenOver(int ageSeconds, bool takenOver)
    {
        // P3 AC 17 (F3, D-047): Idempotency:InProgressTimeoutSeconds = 120.
        var key = Guid.NewGuid().ToString("D");
        const string body = """{"value":"retry"}""";
        await InsertInProgressAsync(key, Hash("POST", Path, body), ageSeconds);

        var response = await SendAsync(key, body);

        if (takenOver)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Created);
            await using var db = factory.CreateDbContext();
            var row = await db.IdempotencyKeys.AsNoTracking().SingleAsync(r => r.Scope == Scope && r.Key == key, TestContext.Current.CancellationToken);
            row.ResponseStatus.ShouldBe(201);
            row.CreatedAt.ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddSeconds(-60));
        }
        else
        {
            await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "common.idempotency_in_progress");
        }
    }

    [Fact]
    public async Task StaleInProgressRow_WithAnotherHash_Returns422()
    {
        var key = Guid.NewGuid().ToString("D");
        await InsertInProgressAsync(key, Hash("POST", Path, """{"value":"first"}"""), 600);

        var response = await SendAsync(key, """{"value":"second"}""");

        await response.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "common.idempotency_key_reused");
    }

    [Fact]
    public async Task ExpiredKey_IsTreatedAsNew()
    {
        var key = Guid.NewGuid().ToString("D");
        await using (var db = factory.CreateDbContext())
        {
            var past = DateTimeOffset.UtcNow.AddDays(-2);
            db.IdempotencyKeys.Add(new IdempotencyRecord
            {
                Scope = Scope,
                Key = key,
                RequestHash = "old",
                ResponseStatus = 201,
                ResponseBody = """{"value":"old","invocation":0}""",
                CreatedAt = past,
                ExpiresAt = past.AddHours(24),
            });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var response = await SendAsync(key, """{"value":"new"}""");

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ReadJsonAsync(response)).GetProperty("value").GetString().ShouldBe("new");
    }

    [Fact]
    public async Task PurgeJob_DeletesOnlyExpiredRows()
    {
        var expiredKey = Guid.NewGuid().ToString("D");
        var liveKey = Guid.NewGuid().ToString("D");
        var now = DateTimeOffset.UtcNow;
        await using (var db = factory.CreateDbContext())
        {
            db.IdempotencyKeys.AddRange(
                new IdempotencyRecord { Scope = "purge", Key = expiredKey, RequestHash = "h", CreatedAt = now.AddHours(-25), ExpiresAt = now.AddHours(-1) },
                new IdempotencyRecord { Scope = "purge", Key = liveKey, RequestHash = "h", CreatedAt = now, ExpiresAt = now.AddHours(24) });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var deleted = await scope.ServiceProvider.GetRequiredService<PurgeIdempotencyKeysJob>().RunAsync(TestContext.Current.CancellationToken);
            deleted.ShouldBeGreaterThanOrEqualTo(1);
        }

        await using var check = factory.CreateDbContext();
        var remaining = await check.IdempotencyKeys.AsNoTracking().Where(r => r.Scope == "purge").Select(r => r.Key).ToListAsync(TestContext.Current.CancellationToken);
        remaining.ShouldBe([liveKey]);
    }

    private async Task InsertInProgressAsync(string key, string hash, int ageSeconds)
    {
        await using var db = factory.CreateDbContext();
        var createdAt = DateTimeOffset.UtcNow.AddSeconds(-ageSeconds);
        db.IdempotencyKeys.Add(new IdempotencyRecord { Scope = Scope, Key = key, RequestHash = hash, CreatedAt = createdAt, ExpiresAt = createdAt.AddHours(24) });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(string key, string json)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Path)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        return await factory.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

    private static string Hash(string method, string path, string body)
    {
        var bytes = Encoding.UTF8.GetBytes($"{method}\n{path}\n").Concat(Encoding.UTF8.GetBytes(body)).ToArray();
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }
}
