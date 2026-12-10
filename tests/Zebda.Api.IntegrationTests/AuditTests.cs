using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Abstractions;
using Zebda.Domain.Common;
using Zebda.Infrastructure.Persistence;
using Zebda.Infrastructure.Platform;

namespace Zebda.Api.IntegrationTests;

/// <summary>AC 16. Uses a test-only auditable entity in a temporary schema that is dropped afterwards.</summary>
[Collection(ApiCollection.Name)]
public class AuditTests(ZebdaApiFactory factory)
{
    [Fact]
    public async Task AdminChanges_WriteOneAuditRowPerChange()
    {
        var adminId = Guid.CreateVersion7();
        var actor = Actor(ActorKind.Admin, adminId);
        await CreateWidgetTableAsync();
        try
        {
            var widget = new AuditedWidget { Name = "زبدة", Quantity = 1, SecretToken = "s3cr3t-before" };
            await using (var db = CreateContext(actor))
            {
                db.Widgets.Add(widget);
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);

                widget.Quantity = 5;
                widget.SecretToken = "s3cr3t-after";
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);

                db.Widgets.Remove(widget);
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            var logs = await LoadLogsAsync(widget.Id);

            logs.Select(l => l.Action).ShouldBe(["audited_widget.create", "audited_widget.update", "audited_widget.delete"]);
            logs.ShouldAllBe(l => l.AdminUserId == adminId && l.EntityType == "audited_widget" && l.EntityId == widget.Id.ToString());
            logs.ShouldAllBe(l => l.Ip == "10.0.0.1" && l.UserAgent == "tests");

            logs[0].Before.ShouldBeNull();
            Json(logs[0].After)["name"].GetString().ShouldBe("زبدة");
            Json(logs[1].Before)["quantity"].GetInt32().ShouldBe(1);
            Json(logs[1].After)["quantity"].GetInt32().ShouldBe(5);
            Json(logs[2].Before)["quantity"].GetInt32().ShouldBe(5);
            logs[2].After.ShouldBeNull();

            // [AuditIgnore] properties never reach the audit log.
            logs.ShouldAllBe(l => !LeaksSecret(l.Before) && !LeaksSecret(l.After));
            Json(logs[1].After).ShouldNotContainKey("secretToken");
        }
        finally
        {
            await factory.ExecuteAsync("DROP SCHEMA IF EXISTS audit_test CASCADE");
        }
    }

    [Theory]
    [InlineData(ActorKind.Customer)]
    [InlineData(ActorKind.Anonymous)]
    [InlineData(ActorKind.System)]
    public async Task NonAdminChanges_AreNotAudited(ActorKind kind)
    {
        await CreateWidgetTableAsync();
        try
        {
            var widget = new AuditedWidget { Name = "x", Quantity = 1, SecretToken = "t" };
            await using (var db = CreateContext(Actor(kind, Guid.CreateVersion7())))
            {
                db.Widgets.Add(widget);
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            (await LoadLogsAsync(widget.Id)).ShouldBeEmpty();
        }
        finally
        {
            await factory.ExecuteAsync("DROP SCHEMA IF EXISTS audit_test CASCADE");
        }
    }

    [Fact]
    public async Task AdminWithoutId_Throws()
    {
        await using var db = CreateContext(Actor(ActorKind.Admin, null));
        db.Widgets.Add(new AuditedWidget { Name = "x", Quantity = 1, SecretToken = "t" });

        await Should.ThrowAsync<InvalidOperationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    private static ICurrentActor Actor(ActorKind kind, Guid? id)
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.Kind.Returns(kind);
        actor.Id.Returns(id);
        actor.Ip.Returns("10.0.0.1");
        actor.UserAgent.Returns("tests");
        return actor;
    }

    private AuditTestDbContext CreateContext(ICurrentActor actor)
    {
        var options = new DbContextOptionsBuilder<AuditTestDbContext>();
        ZebdaDbContext.ConfigureNpgsql(options, factory.ConnectionString);
        options.AddInterceptors(new AuditSaveChangesInterceptor(actor, TimeProvider.System));
        return new AuditTestDbContext(options.Options);
    }

    private Task CreateWidgetTableAsync() => factory.ExecuteAsync(
        """
        CREATE SCHEMA IF NOT EXISTS audit_test;
        CREATE TABLE IF NOT EXISTS audit_test.audited_widgets (id uuid PRIMARY KEY, name text NOT NULL, quantity integer NOT NULL, secret_token text NOT NULL);
        """);

    private async Task<List<AuditLog>> LoadLogsAsync(Guid entityId)
    {
        await using var db = factory.CreateDbContext();
        return await db.AuditLogs.AsNoTracking()
            .Where(l => l.EntityId == entityId.ToString())
            .OrderBy(l => l.Id)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private static bool LeaksSecret(string? json) =>
        json is not null && (json.Contains("secretToken", StringComparison.Ordinal) || json.Contains("s3cr3t", StringComparison.Ordinal));

    private static Dictionary<string, JsonElement> Json(string? json) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json!)!;

    public sealed class AuditedWidget : Entity, IAuditable
    {
        public string Name { get; set; } = string.Empty;

        public int Quantity { get; set; }

        [AuditIgnore]
        public string SecretToken { get; set; } = string.Empty;
    }

    private sealed class AuditTestDbContext(DbContextOptions<AuditTestDbContext> options) : ZebdaDbContext(options)
    {
        public DbSet<AuditedWidget> Widgets => Set<AuditedWidget>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<AuditedWidget>(widget =>
            {
                widget.ToTable("audited_widgets", "audit_test");
                widget.HasKey(w => w.Id);
                widget.Property(w => w.Id).ValueGeneratedNever();
            });
        }
    }
}
