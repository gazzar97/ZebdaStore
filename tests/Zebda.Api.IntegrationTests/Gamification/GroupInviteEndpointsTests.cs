using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Groups;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Persistence;
using static Zebda.Api.IntegrationTests.Gamification.GroupTestHelpers;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>P5 B3d over HTTP: opening an invite and joining with it. The view of a group itself is in <see cref="GroupOrderEndpointsTests"/>.</summary>
[Collection(ApiCollection.Name)]
public class GroupInviteEndpointsTests(ZebdaApiFactory factory)
{
    private const string Notice = "الطلب الجماعي ده مفيهوش مكافأة، ولسه ممكن إضافة منتجات";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Guid> CampaignAsync(JsonObject? body = null) => await (await factory.SuperAdminClientAsync()).CampaignInAsync("Active", body);

    private Task<JsonElement> PreviewAsync(string code) => OkAsync(factory.Client().GetAsync($"{Url}/invite/{code}", Ct));

    private static (string? Status, int Seconds, int Members, bool IsFull) State(JsonElement preview) => (
        preview.GetProperty("status").GetString(), preview.GetProperty("secondsRemaining").GetInt32(), preview.GetProperty("memberCount").GetInt32(), preview.GetProperty("isFull").GetBoolean());

    /// <summary>From the campaign to the goods of a friend, as people do it.</summary>
    [Fact]
    public async Task AFriend_FindsTheCampaign_OpensTheInvite_Joins_AndAdds()
    {
        var admin = await factory.SuperAdminClientAsync();
        var (tea, milk) = (await admin.NewVariantAsync(price: 30_000), await admin.NewVariantAsync(price: 10_000));
        var campaign = await CampaignAsync();
        var (organiser, friend) = (factory.ClientOf(await factory.PersonAsync("أحمد علي")), factory.ClientOf(await factory.PersonAsync("سارة محمود")));
        (await OkAsync(factory.Client().GetAsync("/api/v1/campaigns/active", Ct))).EnumerateArray().Select(c => c.GetProperty("id").GetGuid()).ShouldContain(campaign);
        await organiser.SetItemOkAsync(tea, 1);
        var created = await OkAsync(organiser.PostAsJsonAsync(Url, new { campaignId = campaign }, Ct), HttpStatusCode.Created);
        var (id, code) = (created.GetProperty("id").GetGuid(), created.GetProperty("inviteCode").GetString()!);

        var preview = await PreviewAsync(code);
        (preview.GetProperty("organiserFirstName").GetString(), preview.GetProperty("campaignTitle").GetString()).ShouldBe(("أحمد", "اطلب مع صحابك"));
        preview.GetProperty("rewardText").GetString().ShouldBe(created.GetProperty("campaign").GetProperty("rewardText").GetString());
        State(preview).Members.ShouldBe(0);

        var joined = await OkAsync(friend.JoinAsync(code));
        joined.GetProperty("id").GetGuid().ShouldBe(id);
        (joined.GetProperty("viewerRole").GetString(), joined.GetProperty("canManage").GetBoolean(), joined.GetProperty("memberCount").GetInt32()).ShouldBe(("Member", false, 1));
        joined.GetProperty("viewerMemberId").GetGuid().ShouldBe(Rows(joined)[1].GetProperty("memberId").GetGuid());
        Nulls(joined).ShouldBe(["inviteUrl", "reward", "totals", "organiserLimitReached", "noRewardText", "orderId", "orderStatus"]);
        Nulls(Rows(joined)[0]).ShouldBe(["joinedVia", "subtotal", "qualification", "items"]);
        Nulls(Rows(joined)[1]).ShouldBeEmpty();

        await OkAsync(friend.PutAsJsonAsync($"{Url}/{id}/items/{milk}", new { quantity = 1 }, Ct));
        var row = Rows(await organiser.GroupAsync(id))[1];
        (row.GetProperty("firstName").GetString(), row.Long("subtotal"), row.GetProperty("qualification").GetProperty("status").GetString()).ShouldBe(("سارة", 10_000, "Qualifies"));
        row.GetProperty("items").EnumerateArray().ShouldHaveSingleItem().GetProperty("variantId").GetGuid().ShouldBe(milk);
        State(await PreviewAsync(code)).Members.ShouldBe(1);
    }

    /// <summary>AC 1.</summary>
    [Fact]
    public async Task Join_IsRefused_WithTheDocumentedCodes()
    {
        var campaign = await CampaignAsync(CampaignTestHelpers.Body().With("rules.group.maxMembers", 2)
            .With("rules.organiserReward.tiers", new JsonArray(new JsonObject { ["qualifyingMembers"] = 1, ["value"] = 500 })));
        var people = await factory.PeopleAsync(6);
        var clients = people.Select(p => factory.ClientOf(p)).ToList();
        var group = await factory.OpenGroupAsync(people[0], campaign);
        var other = await factory.OpenGroupAsync(people[5], campaign);

        await RefusedAsync(clients[1].JoinAsync("ZZZZZZZZ"), GroupErrors.NotFound);
        await RefusedAsync(clients[1].JoinAsync("nope"), GroupErrors.NotFound);
        Of(await RefusedAsync(clients[0].JoinAsync(group.InviteCode), GroupErrors.OrganiserCannotJoin)).ShouldBe(group.Id);

        await OkAsync(clients[1].JoinAsync(group.InviteCode));
        var view = await OkAsync(clients[2].JoinAsync(group.InviteCode));
        Of(await RefusedAsync(clients[1].JoinAsync(group.InviteCode), GroupErrors.AlreadyMember)).ShouldBe(group.Id);
        Of(await RefusedAsync(clients[1].JoinAsync(other.InviteCode), GroupErrors.MemberOfOtherGroup)).ShouldBe(group.Id);
        Of(await RefusedAsync(clients[3].JoinAsync(group.InviteCode), GroupErrors.Full)).ShouldBeNull();

        await OkAsync(clients[0].DeleteAsync($"{Url}/{group.Id}/members/{view.GetProperty("viewerMemberId").GetGuid()}", Ct));
        Of(await RefusedAsync(clients[2].JoinAsync(group.InviteCode), GroupErrors.MemberRemoved)).ShouldBeNull();

        await factory.MakeOverdueAsync(group.Id);
        Of(await RefusedAsync(clients[4].JoinAsync(group.InviteCode), GroupErrors.Expired)).ShouldBeNull();
        (await factory.CancelGroupAsync(people[5], other)).Code().ShouldBe("ok");
        Of(await RefusedAsync(clients[4].JoinAsync(other.InviteCode), GroupErrors.Closed)).ShouldBeNull();

        static Guid? Of(JsonElement problem) => problem.TryGetProperty("groupOrderId", out var id) ? id.GetGuid() : null;
    }

    /// <summary>AC 2. The fields are exactly these, so also no <c>noRewardText</c>.</summary>
    [Fact]
    public async Task ThePreview_AnswersForEveryStatus()
    {
        var campaign = await CampaignAsync();
        var people = await factory.PeopleAsync(7);
        var group = await factory.OpenGroupAsync(people[0], campaign);

        var open = await PreviewAsync(group.InviteCode);
        open.EnumerateObject().Select(p => p.Name).ShouldBe(
        [
            "status", "organiserFirstName", "campaignTitle", "participationRuleText", "rewardText", "inviteeRewardText", "memberCount", "isFull", "expiresAt", "secondsRemaining",
        ]);
        (open.GetProperty("status").GetString(), open.GetProperty("isFull").GetBoolean()).ShouldBe(("Open", false));
        open.GetProperty("secondsRemaining").GetInt32().ShouldBeInRange(7_000, 7_200);
        open.GetProperty("expiresAt").GetDateTimeOffset().ShouldBe(group.ExpiresAt);
        open.GetProperty("expiresAt").GetString().ShouldEndWith("Z");
        Nulls(open).ShouldBe(["inviteeRewardText"]);

        foreach (var friend in people.Skip(1).Take(5))
        {
            (await factory.JoinGroupAsync(friend, group)).Code().ShouldBe("ok");
        }

        var full = State(await PreviewAsync(group.InviteCode));
        (full.Status, full.Members, full.IsFull).ShouldBe(("Open", 5, true));
        (await factory.LeaveGroupAsync(people[1], group)).Code().ShouldBe("ok");
        full = State(await PreviewAsync(group.InviteCode));
        (full.Members, full.IsFull).ShouldBe((4, false));

        await factory.MakeOverdueAsync(group.Id);
        State(await PreviewAsync(group.InviteCode)).ShouldBe(("Expired", 0, 4, false));
        (await factory.LoadGroupAsync(group.Id)).Status.ShouldBe(GroupOrderStatus.Open);
        await factory.ExecuteAsync($"UPDATE gamification.group_orders SET status = 'Expired', closed_at = now() WHERE id = '{group.Id}'");
        State(await PreviewAsync(group.InviteCode)).ShouldBe(("Expired", 0, 4, false));

        var cancelled = await factory.OpenGroupAsync(people[6], campaign);
        (await factory.CancelGroupAsync(people[6], cancelled)).Code().ShouldBe("ok");
        State(await PreviewAsync(cancelled.InviteCode)).ShouldBe(("Cancelled", 0, 0, false));

        var checkedOut = await factory.LoadGroupAsync(await factory.SeedGroupAsync(campaign, people[0].Id, DateTimeOffset.UtcNow, [new(people[1].Id, "Qualified")], "Applied"));
        State(await PreviewAsync(checkedOut.InviteCode)).ShouldBe(("CheckedOut", 0, 1, false));

        await RefusedAsync(factory.Client().GetAsync($"{Url}/invite/ZZZZZZZZ", Ct), GroupErrors.NotFound);
        await RefusedAsync(factory.Client().GetAsync($"{Url}/invite/nope", Ct), GroupErrors.NotFound);
    }

    /// <summary>The group keeps its rules; the title is that of now. A paused or ended campaign does not close its groups (08 §2).</summary>
    [Theory]
    [InlineData("pause")]
    [InlineData("end")]
    public async Task AnInvite_Works_AfterItsCampaignChanged(string action)
    {
        var admin = await factory.SuperAdminClientAsync();
        var campaign = await CampaignAsync(CampaignTestHelpers.Body().With("rules.inviteeReward.enabled", true));
        var people = await factory.PeopleAsync(2);
        var group = await factory.OpenGroupAsync(people[0], campaign);
        var before = await PreviewAsync(group.InviteCode);

        await factory.ExecuteAsync(
            $"UPDATE gamification.campaigns SET title = 'عنوان جديد', rules = jsonb_set(jsonb_set(jsonb_set(rules, '{{participation,minMemberSubtotal}}', '1'), '{{organiserReward,maxAmount}}', '1'), '{{inviteeReward,enabled}}', 'false') WHERE id = '{campaign}'");
        await admin.CampaignActionOkAsync(campaign, action);

        var after = await PreviewAsync(group.InviteCode);
        after.GetProperty("campaignTitle").GetString().ShouldBe("عنوان جديد");
        foreach (var text in new[] { "participationRuleText", "rewardText", "inviteeRewardText" })
        {
            after.GetProperty(text).GetString().ShouldBe(before.GetProperty(text).GetString());
        }

        after.GetProperty("inviteeRewardText").GetString().ShouldBe("كل صديق محسوب يحصل بعد توصيل الطلب على رصيد مكافآت 20 جنيه، صالح لمدة 30 يوم.");
        (await OkAsync(factory.ClientOf(people[1]).JoinAsync(group.InviteCode))).GetProperty("status").GetString().ShouldBe("Open");
    }

    /// <summary>AC 4: nobody waits for a reward that does not come (D-075), but the preview does not tell it (P5 spec Q20).</summary>
    [Fact]
    public async Task AtTheLimit_TheAnswerOfJoin_AlreadyHasTheNotice()
    {
        var campaign = await CampaignAsync();
        var people = await factory.PeopleAsync(2);
        var group = await factory.OpenGroupAsync(people[0], campaign);
        for (var i = 1; i <= 3; i++)
        {
            await factory.SeedGroupAsync(campaign, people[0].Id, DateTimeOffset.UtcNow.AddDays(-i), [new(Guid.CreateVersion7(), "Qualified")], "Granted");
        }

        var preview = await PreviewAsync(group.InviteCode);
        var client = factory.ClientOf(people[1]);
        var joined = await OkAsync(client.JoinAsync(group.InviteCode));

        preview.TryGetProperty("noRewardText", out _).ShouldBeFalse();
        joined.GetProperty("noRewardText").GetString().ShouldBe(Notice);
        (await client.GroupAsync(group.Id)).GetProperty("noRewardText").GetString().ShouldBe(Notice);
    }

    /// <summary>AC 7.</summary>
    [Fact]
    public async Task TheCode_WorksAsPeopleTypeIt()
    {
        var people = await factory.PeopleAsync(2);
        var group = await factory.OpenGroupAsync(people[0], await CampaignAsync());
        var stored = $"A0{group.InviteCode[2..]}";
        await factory.ExecuteAsync($"UPDATE gamification.group_orders SET invite_code = '{stored}' WHERE id = '{group.Id}'");
        var typed = "aO" + stored[2..].ToLowerInvariant();

        (await PreviewAsync(typed)).GetProperty("status").GetString().ShouldBe("Open");
        (await OkAsync(factory.ClientOf(people[1]).JoinAsync(typed))).GetProperty("inviteCode").GetString().ShouldBe(stored);
    }

    /// <summary>AC 8.</summary>
    [Fact]
    public async Task Join_NeedsASignedInCustomerWithAProfile_AndAPreviewNobody()
    {
        var (organiser, blocked, nameless) = (await factory.PersonAsync(), await factory.PersonAsync(), await factory.SignInCustomerAsync());
        var group = await factory.OpenGroupAsync(organiser, await CampaignAsync());
        await factory.SetCustomerStatusAsync(blocked.Id, CustomerStatus.Blocked);

        (await factory.Client().JoinAsync(group.InviteCode)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await (await factory.SuperAdminClientAsync()).JoinAsync(group.InviteCode)).StatusCode.ShouldBeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
        await RefusedAsync(factory.ClientOf(blocked).JoinAsync(group.InviteCode), IdentityErrors.CustomerBlocked);
        await RefusedAsync(factory.Client(nameless.AccessToken).JoinAsync(group.InviteCode), IdentityErrors.ProfileIncomplete);

        State(await PreviewAsync(group.InviteCode)).Members.ShouldBe(0);
        await OkAsync(factory.Client().GetAsync("/api/v1/campaigns/active", Ct));
    }

    /// <summary>AC 9: a client that lost the answer opens the group it is told, also when the group closed in between.</summary>
    [Fact]
    public async Task Join_CanBeSentTwice()
    {
        var people = await factory.PeopleAsync(2);
        var group = await factory.OpenGroupAsync(people[0], await CampaignAsync());
        var client = factory.ClientOf(people[1]);
        await OkAsync(client.JoinAsync(group.InviteCode));
        var events = await factory.EventsAsync(group.Id);
        events.Select(e => e.Split(' ')[0]).ShouldBe(["GroupCreated", "MemberJoined"]);

        (await RefusedAsync(client.JoinAsync(group.InviteCode), GroupErrors.AlreadyMember)).GetProperty("groupOrderId").GetGuid().ShouldBe(group.Id);
        (await factory.EventsAsync(group.Id)).ShouldBe(events);

        (await factory.CancelGroupAsync(people[0], group)).Code().ShouldBe("ok");
        (await RefusedAsync(client.JoinAsync(group.InviteCode), GroupErrors.AlreadyMember)).GetProperty("groupOrderId").GetGuid().ShouldBe(group.Id);
        (await client.GroupAsync(group.Id)).GetProperty("status").GetString().ShouldBe("Cancelled");
    }

    /// <summary>As for create: the address of the connection and never a header (D-081), and the phone of the session.</summary>
    [Fact]
    public async Task Join_StoresTheAddressOfTheConnection_AndThePhoneOfTheSession()
    {
        var organiser = await factory.PersonAsync();
        var session = await factory.SignInCustomerAsync(platform: "Web");
        (await factory.Client(session.AccessToken).PutAsJsonAsync("/api/v1/me", new { fullName = "سارة محمود" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var group = await factory.OpenGroupAsync(organiser, await CampaignAsync());
        var client = factory.Client(session.AccessToken, "::ffff:198.51.100.151");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.66");
        client.DefaultRequestHeaders.Add("X-Zebda-Client-Ip", "203.0.113.68");

        await OkAsync(client.JoinAsync(group.InviteCode));

        var phone = (await factory.QueryAsync($"SELECT encode(device_id_hash, 'hex') FROM identity.customer_devices WHERE customer_id = '{session.CustomerId}'", r => r.GetString(0))).Single();
        (await factory.QueryAsync(
                $"SELECT join_ip, join_device_hash, joined_via FROM gamification.group_order_members WHERE group_order_id = '{group.Id}' AND customer_id = '{session.CustomerId}'",
                r => (r.GetString(0), r.GetString(1), r.GetString(2))))
            .ShouldBe([("198.51.100.151", phone, "Web")]);
    }

    /// <summary>Anybody may ask, so the preview must be cheap: no lock, no write, and not more queries for a larger group.</summary>
    [Fact]
    public async Task ThePreview_IsAFixedNumberOfQueries_WithoutALock()
    {
        var counter = new CommandCounter();
        await using var host = factory.HostWith(s => s.ConfigureDbContext<ZebdaDbContext>(o => o.AddInterceptors(counter)));
        var client = host.CreateClient();
        var people = await factory.PeopleAsync(6);
        var group = await factory.OpenGroupAsync(people[0], await CampaignAsync());
        async Task<int> CountAsync(string code, HttpStatusCode status = HttpStatusCode.OK)
        {
            counter.Statements.Clear();
            (await client.GetAsync($"{Url}/invite/{code}", Ct)).StatusCode.ShouldBe(status);
            counter.Statements.ShouldAllBe(s => s.StartsWith("SELECT", StringComparison.Ordinal) && !s.Contains("FOR UPDATE"));
            return counter.Statements.Count;
        }

        var alone = await CountAsync(group.InviteCode);
        alone.ShouldBe(2); // the group with its count, and the organiser's name
        foreach (var friend in people.Skip(1))
        {
            (await factory.JoinGroupAsync(friend, group)).Code().ShouldBe("ok");
        }

        await using var other = new NpgsqlConnection(factory.ConnectionString);
        await other.OpenAsync(Ct);
        await using var transaction = await other.BeginTransactionAsync(Ct);
        await using (var command = new NpgsqlCommand($"SELECT 1 FROM gamification.group_orders WHERE id = '{group.Id}' FOR UPDATE", other, transaction))
        {
            await command.ExecuteNonQueryAsync(Ct);
        }

        (await CountAsync(group.InviteCode).WaitAsync(TimeSpan.FromSeconds(30), Ct)).ShouldBe(alone);
        (await CountAsync("nope", HttpStatusCode.NotFound)).ShouldBe(0);
    }
}
