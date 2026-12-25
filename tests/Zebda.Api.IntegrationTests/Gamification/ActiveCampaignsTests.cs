using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Infrastructure.Persistence;
using static Zebda.Api.IntegrationTests.Gamification.GroupTestHelpers;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>P5 B3d AC 5: <c>GET /campaigns/active</c> and <c>campaigns</c> on <c>GET /home</c>. Campaigns of other tests are ended first.</summary>
[Collection(ApiCollection.Name)]
public class ActiveCampaignsTests(ZebdaApiFactory factory) : IAsyncLifetime
{
    private const string Active = "/api/v1/campaigns/active";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ExecuteAsync("UPDATE gamification.campaigns SET status = 'Ended', paused_by_budget = false WHERE status <> 'Ended'");

    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    private async Task<List<JsonElement>> ActiveAsync() => [.. (await OkAsync(factory.Client().GetAsync(Active, Ct))).EnumerateArray()];

    private async Task<List<JsonElement>> OnHomeAsync() => [.. (await OkAsync(factory.Client().GetAsync("/api/v1/home", Ct))).GetProperty("campaigns").EnumerateArray()];

    private static IEnumerable<Guid> Ids(IEnumerable<JsonElement> campaigns) => campaigns.Select(c => c.GetProperty("id").GetGuid());

    [Fact]
    public async Task ACampaign_IsDescribedByItsRules()
    {
        var admin = await factory.SuperAdminClientAsync();
        var banner = await admin.UploadImageIdAsync();
        var rich = await admin.CampaignInAsync("Active", CampaignTestHelpers.Body(endsAt: DateTimeOffset.UtcNow.AddDays(3))
            .With("priority", 1).With("bannerImageId", banner.ToString()).With("rules.inviteeReward.enabled", true).With("rules.group.joinWindowMinutes", 90)
            .With("rules.organiserReward.kind", "Credit").With("rules.organiserReward.valueType", "Fixed"));
        var plain = await admin.CampaignInAsync("Active", CampaignTestHelpers.Body().With("priority", 2).With("description", string.Empty));

        var campaigns = await ActiveAsync();

        Ids(campaigns).ShouldBe([rich, plain]);
        campaigns[0].EnumerateObject().Select(p => p.Name).ShouldBe(
            ["id", "title", "description", "bannerUrl", "participationRuleText", "tiers", "inviteeRewardText", "joinWindowMinutes", "maxMembers", "endsAt"]);
        string? Text(int campaign, string name) => campaigns[campaign].GetProperty(name).GetString();
        (Text(0, "title"), Text(0, "description"), Text(0, "bannerUrl")).ShouldBe(("اطلب مع صحابك", "وفر أكتر\nمع أصحابك", $"/api/v1/images/{banner}/large"));
        (Text(1, "description"), Text(1, "bannerUrl"), Text(1, "inviteeRewardText")).ShouldBe((string.Empty, null, null));
        Text(0, "participationRuleText").ShouldBe("كل صديق يضيف منتجات بقيمة 100 جنيه على الأقل يُحسب في المكافأة.");
        Text(0, "inviteeRewardText").ShouldBe("كل صديق محسوب يحصل بعد توصيل الطلب على رصيد مكافآت 20 جنيه، صالح لمدة 30 يوم.");
        campaigns.Select(c => string.Join(" | ", c.GetProperty("tiers").EnumerateArray().Select(t => $"{t.GetProperty("qualifyingMembers").GetInt32()} {t.GetProperty("text").GetString()}"))).ShouldBe(
            ["1 رصيد مكافآت 5 جنيه | 2 رصيد مكافآت 8 جنيه | 4 رصيد مكافآت 12 جنيه", "1 خصم 5% | 2 خصم 8% | 4 خصم 12%"]);
        (campaigns[0].GetProperty("joinWindowMinutes").GetInt32(), campaigns[0].GetProperty("maxMembers").GetInt32()).ShouldBe((90, 5));
        Text(0, "endsAt").ShouldEndWith("Z");
        campaigns[0].GetProperty("endsAt").GetDateTimeOffset().ShouldBe((await admin.GetCampaignAsync(rich)).Campaign.GetProperty("endsAt").GetDateTimeOffset());
        (await OnHomeAsync()).Select(c => c.GetRawText()).ShouldBe(campaigns.Select(c => c.GetRawText()));
    }

    /// <summary>Lower priority first, then the id; <c>/home</c> stops after five.</summary>
    [Fact]
    public async Task TheyAreOrdered_AndHomeHasTheFirstFive()
    {
        var admin = await factory.SuperAdminClientAsync();
        var created = new List<(int Priority, Guid Id)>();
        foreach (var priority in new[] { 30, 10, 20, 10, 40, 0 })
        {
            created.Add((priority, await admin.CampaignInAsync("Active", CampaignTestHelpers.Body().With("priority", priority))));
        }

        var expected = created.OrderBy(c => c.Priority).ThenBy(c => c.Id.ToString(), StringComparer.Ordinal).Select(c => c.Id).ToList();
        Ids(await ActiveAsync()).ShouldBe(expected);
        Ids(await OnHomeAsync()).ShouldBe(expected.Take(5));
    }

    [Theory]
    [InlineData("Draft")]
    [InlineData("Scheduled")]
    [InlineData("Paused")]
    [InlineData("Ended")]
    public async Task OnlyAnActiveCampaign_Appears(string status)
    {
        await (await factory.SuperAdminClientAsync()).CampaignInAsync(status);

        (await ActiveAsync()).ShouldBeEmpty();
        (await OnHomeAsync()).ShouldBeEmpty();
    }

    /// <summary>The query repeats <see cref="Campaign.IsLive(DateTimeOffset)"/>, because SQL cannot call it. A job may close a campaign late.</summary>
    [Theory]
    [InlineData(true, -1, false)]
    [InlineData(true, 0, true)]
    [InlineData(false, -1, true)]
    [InlineData(false, 0, false)]
    public async Task TheWindow_IsThatOfTheCampaign(bool atStart, int microseconds, bool isLive)
    {
        var id = await (await factory.SuperAdminClientAsync()).CampaignInAsync("Active");
        await using var db = factory.CreateDbContext();
        var campaign = await db.Campaigns.AsNoTracking().SingleAsync(c => c.Id == id, Ct);
        var now = (atStart ? campaign.StartsAt : campaign.EndsAt).AddMicroseconds(microseconds);
        campaign.IsLive(UtcTime.ToStored(now)).ShouldBe(isLive);

        using (factory.Clock.Freeze(now))
        {
            Ids(await ActiveAsync()).ShouldBe(isLive ? [id] : []);
            Ids(await OnHomeAsync()).ShouldBe(isLive ? [id] : []);
        }
    }

    [Fact]
    public async Task ManyCampaigns_AreOneQuery()
    {
        var counter = new CommandCounter();
        await using var host = factory.HostWith(s => s.ConfigureDbContext<ZebdaDbContext>(o => o.AddInterceptors(counter)));
        var (admin, client) = (await factory.SuperAdminClientAsync(), host.CreateClient());
        for (var expected = 1; expected <= 4; expected++)
        {
            await admin.CampaignInAsync("Active");
            counter.Statements.Clear();
            (await OkAsync(client.GetAsync(Active, Ct))).GetArrayLength().ShouldBe(expected);
            counter.Statements.Count.ShouldBe(1);
        }
    }
}
