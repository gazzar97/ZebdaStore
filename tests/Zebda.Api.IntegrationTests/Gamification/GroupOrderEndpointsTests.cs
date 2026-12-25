using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Gamification;
using Zebda.Application.Gamification.Groups;
using Zebda.Domain.Cart;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Groups;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Persistence;
using static Zebda.Api.IntegrationTests.Gamification.GroupTestHelpers;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>P5 B3c over HTTP: the views, the answers of the commands and their errors. What nobody may see is in <see cref="GroupOrderPrivacyTests"/>.</summary>
[Collection(ApiCollection.Name)]
public class GroupOrderEndpointsTests(ZebdaApiFactory factory) : IAsyncLifetime
{
    private const string Notice = "الطلب الجماعي ده مفيهوش مكافأة، ولسه ممكن إضافة منتجات";
    private const string Note = "المكافأة لا تُضاف الآن، لأن الخصومات الحالية أفضل لك أو وصلت للحد الأقصى";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await factory.EndAllPromotionsAsync();
        await factory.ResetSettingsAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await factory.EndAllPromotionsAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>All nine, as somebody would call them.</summary>
    public static TheoryData<string, string, string?> Endpoints => new()
    {
        { "POST", "", "{\"campaignId\":\"0197f000-0000-7000-8000-000000000001\"}" },
        { "GET", "/mine", null },
        { "GET", "/{id}", null },
        { "PUT", "/{id}/items/{variant}", "{\"quantity\":1}" },
        { "DELETE", "/{id}/items/{variant}", null },
        { "POST", "/{id}/leave", null },
        { "DELETE", "/{id}/members/{member}", null },
        { "DELETE", "/{id}/members/{member}/items/{variant}", null },
        { "POST", "/{id}/cancel", null },
    };

    private async Task<Guid> CampaignAsync(JsonObject? body = null) => await (await factory.SuperAdminClientAsync()).CampaignInAsync("Active", body);

    private async Task<Guid> ProductAsync(long price = 10_000, int stock = 100) => await (await factory.SuperAdminClientAsync()).NewVariantAsync(stock, price);

    private static Task<HttpResponseMessage> CreateAsync(HttpClient client, Guid? campaignId) => client.PostAsJsonAsync(Url, new { campaignId }, Ct);

    private static Task<HttpResponseMessage> SetAsync(HttpClient client, Guid group, Guid variant, int quantity) =>
        client.PutAsJsonAsync($"{Url}/{group}/items/{variant}", new { quantity }, Ct);

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string path, string? body, Guid group = default, Guid member = default, Guid variant = default)
    {
        var url = Url + path.Replace("{id}", group.ToString(), StringComparison.Ordinal)
            .Replace("{member}", member.ToString(), StringComparison.Ordinal).Replace("{variant}", variant.ToString(), StringComparison.Ordinal);
        return body is null ? client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url), Ct) : client.SendRawAsync(new HttpMethod(method), url, body);
    }

    private static Guid MemberId(JsonElement view, int row) => Rows(view)[row].GetProperty("memberId").GetGuid();

    private static async Task<List<JsonElement>> MineAsync(HttpClient client, string query = "") =>
        [.. (await OkAsync(client.GetAsync($"{Url}/mine{query}", Ct))).GetProperty("items").EnumerateArray()];

    /// <summary>Example 1 of B3b: A has dairy on promotion, C is 2,000 short, and D is on A's phone and typed no name.</summary>
    private async Task<(Guid Group, List<GroupPerson> People)> DocumentedGroupAsync()
    {
        var admin = await factory.SuperAdminClientAsync();
        var dairy = await admin.CreateCategoryIdAsync();
        var (_, milk) = await admin.PublishProductAsync(dairy, price: 20_000);
        await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(scope: "Category", targetIds: [dairy]));
        List<GroupPerson> people = [await factory.PersonAsync("أحمد علي"), await factory.PersonAsync("عبد الرحمن سعيد"), await factory.PersonAsync("سارة محمود")];
        people.Add(new(await factory.SignInCustomerAsync(deviceId: people[0].Session.DeviceId, platform: "Web")));
        var group = await factory.FilledGroupAsync(
            await CampaignAsync(),
            (people[0], [(milk, 1), (await ProductAsync(10_000), 1)]),
            (people[1], [(await ProductAsync(15_000), 1)]),
            (people[2], [(await ProductAsync(8_000), 1)]),
            (people[3], [(await ProductAsync(12_000), 1)]));
        return (group.Id, people);
    }

    /// <summary>AC 2.</summary>
    [Fact]
    public async Task TheOrganiser_SeesTheWholeGroup()
    {
        var (id, people) = await DocumentedGroupAsync();
        var stored = await factory.LoadGroupAsync(id);

        var view = await factory.ClientOf(people[0]).GroupAsync(id);

        view.GetProperty("id").GetGuid().ShouldBe(id);
        view.GetProperty("status").GetString().ShouldBe("Open");
        view.GetProperty("inviteCode").GetString().ShouldBe(stored.InviteCode);
        view.GetProperty("expiresAt").GetDateTimeOffset().ShouldBe(stored.ExpiresAt);
        view.GetProperty("expiresAt").GetString().ShouldEndWith("Z");
        view.GetProperty("secondsRemaining").GetInt32().ShouldBeInRange(7_000, 7_200);
        view.GetProperty("campaign").GetProperty("participationRuleText").GetString().ShouldBe("كل صديق يضيف منتجات بقيمة 100 جنيه على الأقل يُحسب في المكافأة.");
        view.GetProperty("campaign").GetProperty("inviteeRewardText").ValueKind.ShouldBe(JsonValueKind.Null);
        view.GetProperty("organiser").GetProperty("firstName").GetString().ShouldBe("أحمد");
        (view.GetProperty("viewerRole").GetString(), view.GetProperty("canManage").GetBoolean()).ShouldBe(("Organiser", true));
        (view.GetProperty("memberCount").GetInt32(), view.GetProperty("maxMembers").GetInt32()).ShouldBe((3, 5));
        var rows = Rows(view);
        view.GetProperty("viewerMemberId").GetGuid().ShouldBe(rows[0].GetProperty("memberId").GetGuid());
        rows.Select(r => (r.GetProperty("firstName").GetString(), r.GetProperty("role").GetString(), r.GetProperty("itemCount").GetInt32(), r.GetProperty("joinedVia").GetString(), r.Long("subtotal")))
            .ShouldBe([("أحمد", "Organiser", 2, "App", 30_000), ("عبد الرحمن", "Member", 1, "App", 15_000), ("سارة", "Member", 1, "App", 8_000), ("صديق", "Member", 1, "Web", 12_000)]);
        rows[0].GetProperty("qualification").ValueKind.ShouldBe(JsonValueKind.Null);
        rows.Skip(1).Select(r => r.GetProperty("qualification")).Select(q => (q.GetProperty("status").GetString(), q.GetProperty("reasonText").GetString()))
            .ShouldBe([("Qualifies", null), ("NotYet", "أضف منتجات بقيمة 20 جنيه أخرى"), ("NotEligible", "غير مؤهل لهذا العرض")]);
        rows.Select(r => r.GetProperty("items").EnumerateArray().Sum(i => i.Long("lineSubtotal"))).ShouldBe([30_000, 15_000, 8_000, 12_000]);
        view.GetProperty("reward").GetRawText().ShouldBe(
            """{"qualifyingMembers":1,"currentTier":{"qualifyingMembers":1,"text":"خصم 5%","estimatedAmount":3150,"kind":"InstantPercent","noteText":null},"nextTier":{"qualifyingMembers":2,"text":"خصم 8%","membersNeeded":1}}""",
            StringCompareShould.IgnoreLineEndings);
        view.GetProperty("totals").GetRawText().ShouldBe("""{"subtotal":65000,"estimatedTotal":59850}""");
        view.GetProperty("organiserLimitReached").GetBoolean().ShouldBeFalse();
        Nulls(view).ShouldBe(["inviteUrl", "noRewardText", "orderId", "orderStatus"]);
    }

    /// <summary>AC 3, rule 4.</summary>
    [Fact]
    public async Task AFriend_SeesTheOwnRow_AndOnlyTheNamesOfTheOthers()
    {
        var (id, people) = await DocumentedGroupAsync();

        var view = await factory.ClientOf(people[2]).GroupAsync(id);

        (view.GetProperty("viewerRole").GetString(), view.GetProperty("canManage").GetBoolean()).ShouldBe(("Member", false));
        Nulls(view).ShouldBe(["inviteUrl", "reward", "totals", "organiserLimitReached", "noRewardText", "orderId", "orderStatus"]);
        var rows = Rows(view);
        rows.Select(r => (r.GetProperty("firstName").GetString(), r.GetProperty("role").GetString(), r.GetProperty("itemCount").GetInt32()))
            .ShouldBe([("أحمد", "Organiser", 2), ("عبد الرحمن", "Member", 1), ("سارة", "Member", 1), ("صديق", "Member", 1)]);
        foreach (var other in new[] { rows[0], rows[1], rows[3] })
        {
            Nulls(other).ShouldBe(["joinedVia", "subtotal", "qualification", "items"]);
        }

        view.GetProperty("viewerMemberId").GetGuid().ShouldBe(rows[2].GetProperty("memberId").GetGuid());
        (rows[2].GetProperty("joinedVia").GetString(), rows[2].Long("subtotal")).ShouldBe(("App", 8_000));
        rows[2].GetProperty("items").EnumerateArray().ShouldHaveSingleItem().Long("unitPrice").ShouldBe(8_000);
        rows[2].GetProperty("qualification").GetProperty("reasonText").GetString().ShouldBe("أضف منتجات بقيمة 20 جنيه أخرى");
    }

    /// <summary>The cart becomes the group; the answer is the group itself, and its address works.</summary>
    [Fact]
    public async Task Create_AnswersWithTheGroup_AndItsAddress()
    {
        var organiser = await factory.PersonAsync();
        var client = factory.ClientOf(organiser);
        var product = await ProductAsync(20_000);
        await client.SetItemOkAsync(product, 2);

        var response = await CreateAsync(client, await CampaignAsync());

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        var created = await response.JsonAsync();
        response.Headers.Location!.ToString().ShouldBe($"{Url}/{created.GetProperty("id").GetGuid()}");
        Rows(created).ShouldHaveSingleItem().GetProperty("items").EnumerateArray().Select(i => (i.GetProperty("variantId").GetGuid(), i.GetProperty("quantity").GetInt32())).ShouldBe([(product, 2)]);
        (created.GetProperty("totals").Long("subtotal"), created.GetProperty("memberCount").GetInt32()).ShouldBe((40_000, 0));
        var again = await OkAsync(client.GetAsync(response.Headers.Location, Ct));
        again.GetProperty("inviteCode").GetString().ShouldBe(created.GetProperty("inviteCode").GetString());
        (await client.GetCartAsync()).GetProperty("lines").GetArrayLength().ShouldBe(0);
    }

    /// <summary>
    /// The address of the connection; a header that a client can write is not believed (D-081). An IPv4 address looks the same on every
    /// socket, because web joins are compared by it. The phone is that of the session.
    /// </summary>
    [Theory]
    [InlineData("198.51.100.141", "198.51.100.141")]
    [InlineData("::ffff:198.51.100.142", "198.51.100.142")]
    [InlineData("2001:db8::7", "2001:db8::7")]
    public async Task Create_StoresTheAddressOfTheConnection_AndThePhoneOfTheSession(string connection, string stored)
    {
        var organiser = await factory.PersonAsync();
        var client = factory.ClientOf(organiser, connection);
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.66");
        client.DefaultRequestHeaders.Add("X-Real-IP", "203.0.113.67");
        client.DefaultRequestHeaders.Add("X-Zebda-Client-Ip", "203.0.113.68");
        await factory.PutInCartAsync(organiser.Id, (Guid.CreateVersion7(), 1));

        var created = await OkAsync(CreateAsync(client, await CampaignAsync()), HttpStatusCode.Created);

        var phone = (await factory.QueryAsync($"SELECT encode(device_id_hash, 'hex') FROM identity.customer_devices WHERE customer_id = '{organiser.Id}'", r => r.GetString(0))).Single();
        (await factory.QueryAsync($"SELECT join_ip, join_device_hash FROM gamification.group_order_members WHERE group_order_id = '{created.GetProperty("id").GetGuid()}'", r => (r.GetString(0), r.GetString(1))))
            .ShouldBe([(stored, phone)]);
    }

    /// <summary>AC 1, create. Both codes marked G carry the group, so a client that lost the first answer can open it.</summary>
    [Fact]
    public async Task Create_IsRefused_WithTheDocumentedCodes()
    {
        var campaign = await CampaignAsync();
        var (organiser, friend) = (await factory.PersonAsync(), await factory.PersonAsync());
        var client = factory.ClientOf(organiser);

        await RefusedAsync(CreateAsync(client, Guid.CreateVersion7()), GroupErrors.CampaignNotActive);
        await RefusedAsync(CreateAsync(client, campaign), GroupErrors.CartEmpty);
        var group = await factory.OpenGroupAsync(organiser, campaign);
        (await factory.JoinGroupAsync(friend, group)).Code().ShouldBe("ok");

        var open = await RefusedAsync(CreateAsync(client, campaign), GroupErrors.AlreadyOpen);
        var other = await RefusedAsync(CreateAsync(factory.ClientOf(friend), campaign), GroupErrors.MemberOfOtherGroup);

        open.GetProperty("groupOrderId").GetGuid().ShouldBe(group.Id);
        other.GetProperty("groupOrderId").GetGuid().ShouldBe(group.Id);
        await (await factory.SuperAdminClientAsync()).CampaignActionOkAsync(campaign, "end");
        await RefusedAsync(CreateAsync(client, campaign), GroupErrors.CampaignNotActive);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"campaignId\":null}")]
    [InlineData("")]
    public async Task Create_WithoutACampaign_NamesTheField(string body)
    {
        var response = await (await factory.CustomerClientAsync()).SendRawAsync(HttpMethod.Post, Url, body);

        (await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed")).GetProperty("errors").EnumerateObject().Select(e => e.Name).ShouldBe(["campaignId"]);
    }

    /// <summary>Before the group is read, as in the cart (06 §2.6): the group here does not exist.</summary>
    [Theory]
    [InlineData("{\"quantity\":0}")]
    [InlineData("{\"quantity\":1000}")]
    [InlineData("")]
    public async Task SetItem_ChecksTheQuantityFirst(string body)
    {
        var response = await (await factory.CustomerClientAsync()).SendRawAsync(HttpMethod.Put, $"{Url}/{Guid.CreateVersion7()}/items/{Guid.CreateVersion7()}", body);

        var errors = (await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed")).GetProperty("errors");
        errors.EnumerateObject().Select(e => (e.Name, e.Value[0].GetString())).ShouldBe([("quantity", "الكمية يجب أن تكون بين 1 و999")]);
    }

    /// <summary>AC 1, items.</summary>
    [Fact]
    public async Task SetItem_IsRefused_WithTheDocumentedCodes()
    {
        var people = await factory.PeopleAsync(2);
        var (few, limited, gone, dear) = (await ProductAsync(stock: 3), await ProductAsync(), await ProductAsync(), await ProductAsync(60_000));
        var group = await factory.FilledGroupAsync(await CampaignAsync(), (people[0], [(few, 2)]), (people[1], []));
        await factory.ExecuteAsync($"UPDATE catalog.product_variants SET max_per_order = 3 WHERE id = '{limited}'; UPDATE catalog.product_variants SET is_active = false WHERE id = '{gone}'");
        var client = factory.ClientOf(people[1]);

        await RefusedAsync(SetAsync(client, group.Id, Guid.CreateVersion7(), 1), GamificationErrors.NotFound);
        await RefusedAsync(SetAsync(client, group.Id, gone, 1), CartErrors.ItemUnavailable);
        await RefusedAsync(SetAsync(client, group.Id, limited, 4), CartErrors.MaxPerOrderExceeded);
        await RefusedAsync(SetAsync(client, group.Id, few, 2), CartErrors.ItemOutOfStock); // with the organiser's 2
        await RefusedAsync(SetAsync(client, group.Id, dear, 2), GroupErrors.MemberSpendLimit);

        await factory.SeedItemsAsync(group.Id, people[1].Id, [.. Enumerable.Range(0, GroupOrder.MaxLinesPerMember).Select(_ => (Guid.CreateVersion7(), 1))]);
        await RefusedAsync(SetAsync(client, group.Id, few, 1), GroupErrors.LineLimitReached);
    }

    /// <summary>The changed group comes back, as its caller sees it.</summary>
    [Fact]
    public async Task ItemChanges_AnswerWithTheNewView()
    {
        var people = await factory.PeopleAsync(2);
        var (tea, milk) = (await ProductAsync(4_000), await ProductAsync(6_000));
        var group = await factory.FilledGroupAsync(await CampaignAsync(), (people[0], [(tea, 1)]), (people[1], []));
        var (organiser, friend) = (factory.ClientOf(people[0]), factory.ClientOf(people[1]));

        var added = await OkAsync(SetAsync(friend, group.Id, tea, 2));
        added = await OkAsync(SetAsync(friend, group.Id, milk, 1));
        (added.GetProperty("viewerRole").GetString(), Rows(added)[1].Long("subtotal"), Rows(added)[1].GetProperty("qualification").GetProperty("status").GetString()).ShouldBe(("Member", 14_000, "Qualifies"));
        added.GetProperty("reward").ValueKind.ShouldBe(JsonValueKind.Null);

        var fewer = await OkAsync(friend.DeleteAsync($"{Url}/{group.Id}/items/{milk}", Ct));
        (Rows(fewer)[1].GetProperty("itemCount").GetInt32(), Rows(fewer)[1].GetProperty("qualification").GetProperty("reasonText").GetString()).ShouldBe((1, "أضف منتجات بقيمة 20 جنيه أخرى"));

        var own = await OkAsync(SetAsync(organiser, group.Id, tea, 3));
        own.GetProperty("totals").Long("subtotal").ShouldBe(20_000);

        var without = await OkAsync(organiser.DeleteAsync($"{Url}/{group.Id}/members/{MemberId(own, 1)}/items/{tea}", Ct));
        (Rows(without)[1].GetProperty("itemCount").GetInt32(), without.GetProperty("totals").Long("subtotal")).ShouldBe((0, 12_000));

        var alone = await OkAsync(organiser.DeleteAsync($"{Url}/{group.Id}/members/{MemberId(own, 1)}", Ct));
        (Rows(alone).Count, alone.GetProperty("memberCount").GetInt32()).ShouldBe((1, 0));
    }

    /// <summary>A line of a variant shows its issue in every row that has it, and leaves the subtotals (D-076).</summary>
    [Fact]
    public async Task AnIssue_IsOnTheLineOfEverybody()
    {
        var people = await factory.PeopleAsync(2);
        var (tea, milk) = (await ProductAsync(4_000), await ProductAsync(6_000));
        var group = await factory.FilledGroupAsync(await CampaignAsync(), (people[0], [(tea, 2), (milk, 1)]), (people[1], [(tea, 3)]));
        await factory.ExecuteAsync($"UPDATE catalog.product_variants SET stock_qty = 3 WHERE id = '{tea}'");

        var view = await factory.ClientOf(people[0]).GroupAsync(group.Id);

        Rows(view).Select(r => r.Long("subtotal")).ShouldBe([6_000, 0]);
        Rows(view).Select(r => r.GetProperty("items")[0].GetProperty("issue").GetProperty("message").GetString()).ShouldBe(
            [GroupIssueTexts.InsufficientStock, GroupIssueTexts.InsufficientStock]);
        view.GetProperty("totals").Long("subtotal").ShouldBe(6_000);
    }

    /// <summary>AC 1 and 5: whoever is not in the group learns nothing about it, and a friend cannot do what only the organiser may.</summary>
    [Fact]
    public async Task OtherPeople_DoNotFindTheGroup_AndAFriendCannotManageIt()
    {
        var people = await factory.PeopleAsync(5);
        var product = await ProductAsync();
        var group = await factory.FilledGroupAsync(await CampaignAsync(), (people[0], [(product, 1)]), (people[1], [(product, 1)]), (people[2], []), (people[3], []));
        var (organiser, friend) = (factory.ClientOf(people[0]), factory.ClientOf(people[1]));
        var view = await organiser.GroupAsync(group.Id);
        (await factory.ClientOf(people[2]).PostAsync($"{Url}/{group.Id}/leave", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await organiser.DeleteAsync($"{Url}/{group.Id}/members/{MemberId(view, 3)}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var before = await factory.EventsAsync(group.Id);

        var ofTheGroup = Endpoints.Where(e => e.Data.Item2.Contains("{id}", StringComparison.Ordinal)).Select(e => e.Data).ToList();
        ofTheGroup.Count.ShouldBe(7);
        foreach (var outsider in people.Skip(2))
        {
            foreach (var (method, path, body) in ofTheGroup)
            {
                await RefusedAsync(SendAsync(factory.ClientOf(outsider), method, path, body, group.Id, MemberId(view, 1), product), GroupErrors.NotFound);
            }

            (await MineAsync(factory.ClientOf(outsider))).ShouldBeEmpty();
        }

        foreach (var (method, path, body) in ofTheGroup.Where(e => e.Item2.Contains("members", StringComparison.Ordinal) || e.Item2.EndsWith("cancel", StringComparison.Ordinal)))
        {
            await RefusedAsync(SendAsync(friend, method, path, body, group.Id, MemberId(view, 1), product), GroupErrors.NotOrganiser);
        }

        await RefusedAsync(organiser.PostAsync($"{Url}/{group.Id}/leave", null, Ct), GroupErrors.OrganiserCannotLeave);
        await RefusedAsync(organiser.DeleteAsync($"{Url}/{group.Id}/members/{Guid.CreateVersion7()}", Ct), GamificationErrors.NotFound);
        await RefusedAsync(organiser.DeleteAsync($"{Url}/{group.Id}/members/{Guid.CreateVersion7()}/items/{product}", Ct), GamificationErrors.NotFound);
        await RefusedAsync(organiser.GetAsync($"{Url}/{Guid.CreateVersion7()}", Ct), GroupErrors.NotFound);
        (await factory.EventsAsync(group.Id)).ShouldBe(before);
    }

    /// <summary>AC 13, on every endpoint.</summary>
    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task OnlyASignedInCustomerWithAProfile(string method, string path, string? body)
    {
        var (blocked, nameless) = (await factory.PersonAsync(), await factory.SignInCustomerAsync());
        await factory.SetCustomerStatusAsync(blocked.Id, CustomerStatus.Blocked);

        (await SendAsync(factory.Client(), method, path, body)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await SendAsync(await factory.SuperAdminClientAsync(), method, path, body)).StatusCode.ShouldBeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
        await RefusedAsync(SendAsync(factory.ClientOf(blocked), method, path, body), IdentityErrors.CustomerBlocked);
        await RefusedAsync(SendAsync(factory.Client(nameless.AccessToken), method, path, body), IdentityErrors.ProfileIncomplete);
    }

    /// <summary>AC 6. The row still says <c>Open</c> and still has its items; nothing changes when the job runs later.</summary>
    [Fact]
    public async Task AnOverdueGroup_IsExpired_Everywhere()
    {
        var people = await factory.PeopleAsync(2);
        var product = await ProductAsync();
        var group = await factory.FilledGroupAsync(await CampaignAsync(), (people[0], [(product, 1)]), (people[1], [(product, 2)]));
        await factory.MakeOverdueAsync(group.Id);

        foreach (var (person, row) in people.Select((p, i) => (p, i)))
        {
            var client = factory.ClientOf(person);
            var view = await client.GroupAsync(group.Id);
            (view.GetProperty("status").GetString(), view.GetProperty("secondsRemaining").GetInt32()).ShouldBe(("Expired", 0));
            Nulls(view).ShouldBe(["inviteUrl", "reward", "totals", "organiserLimitReached", "noRewardText", "orderId", "orderStatus"]);
            (view.GetProperty("viewerRole").GetString(), view.GetProperty("canManage").GetBoolean()).ShouldBe((row == 0 ? "Organiser" : "Member", false));
            Rows(view).ShouldAllBe(r => r.GetProperty("itemCount").GetInt32() == 0);
            Nulls(Rows(view)[row]).ShouldBe(["subtotal", "qualification", "items"]);

            var mine = (await MineAsync(client)).ShouldHaveSingleItem();
            (mine.GetProperty("status").GetString(), mine.GetProperty("secondsRemaining").GetInt32()).ShouldBe(("Expired", 0));
            (await MineAsync(client, "?status=Open")).ShouldBeEmpty();
            (await MineAsync(client, "?status=expired")).ShouldHaveSingleItem();
        }

        await RefusedAsync(SetAsync(factory.ClientOf(people[1]), group.Id, product, 1), GroupErrors.Expired);
        await RefusedAsync(factory.ClientOf(people[0]).PostAsync($"{Url}/{group.Id}/cancel", null, Ct), GroupErrors.Expired);
        var stored = await factory.LoadGroupAsync(group.Id);
        (stored.Status, stored.Items.Count).ShouldBe((GroupOrderStatus.Open, 2));
    }

    [Fact]
    public async Task ACancelledGroup_StaysVisible_WithoutItems()
    {
        var people = await factory.PeopleAsync(2);
        var product = await ProductAsync();
        var group = await factory.FilledGroupAsync(await CampaignAsync(), (people[0], [(product, 1)]), (people[1], [(product, 2)]));

        var response = await factory.ClientOf(people[0]).PostAsync($"{Url}/{group.Id}/cancel", null, Ct);

        (response.StatusCode, (await response.Content.ReadAsStringAsync(Ct)).Length).ShouldBe((HttpStatusCode.NoContent, 0));
        var view = await factory.ClientOf(people[1]).GroupAsync(group.Id);
        (view.GetProperty("status").GetString(), view.GetProperty("memberCount").GetInt32()).ShouldBe(("Cancelled", 1));
        Rows(view).ShouldAllBe(r => r.GetProperty("itemCount").GetInt32() == 0);
        var ofTheOrganiser = await factory.ClientOf(people[0]).GroupAsync(group.Id);
        (ofTheOrganiser.GetProperty("viewerRole").GetString(), ofTheOrganiser.GetProperty("canManage").GetBoolean()).ShouldBe(("Organiser", false));
        await RefusedAsync(SetAsync(factory.ClientOf(people[1]), group.Id, product, 1), GroupErrors.Closed);
    }

    /// <summary>AC 7. Nothing checks a group out before B4, so the row is seeded; the order is a real one.</summary>
    [Fact]
    public async Task ACheckedOutGroup_LinksToTheOrder()
    {
        var buyer = await factory.NewBuyerAsync();
        var (organiser, friend) = (new GroupPerson(buyer.Session), await factory.PersonAsync());
        var product = await ProductAsync(30_000);
        var order = await buyer.CheckoutIdAsync(product, 1);
        var group = await factory.SeedGroupAsync(await CampaignAsync(), organiser.Id, DateTimeOffset.UtcNow, [new(friend.Id, "Qualified")], "Applied");
        await factory.SeedItemsAsync(group, friend.Id, (product, 1));
        await factory.ExecuteAsync($"UPDATE gamification.group_orders SET order_id = '{order}' WHERE id = '{group}'");

        var ofTheOrganiser = await factory.ClientOf(organiser).GroupAsync(group);
        var ofTheFriend = await factory.ClientOf(friend).GroupAsync(group);

        (ofTheOrganiser.GetProperty("orderId").GetGuid(), ofTheOrganiser.GetProperty("orderStatus").GetString()).ShouldBe((order, "Pending"));
        (ofTheFriend.GetProperty("orderId").ValueKind, ofTheFriend.GetProperty("orderStatus").GetString()).ShouldBe((JsonValueKind.Null, "Pending"));
        (ofTheOrganiser.GetProperty("viewerRole").GetString(), ofTheOrganiser.GetProperty("canManage").GetBoolean()).ShouldBe(("Organiser", false));
        ofTheFriend.GetRawText().ShouldNotContain(order.ToString());
        Nulls(ofTheFriend).ShouldBe(["inviteUrl", "reward", "totals", "organiserLimitReached", "noRewardText", "orderId"]);
        Rows(ofTheFriend).Select(r => r.GetProperty("itemCount").GetInt32()).ShouldBe([0, 1]);
        Nulls(Rows(ofTheFriend)[1]).ShouldBe(["subtotal", "qualification", "items"]);

        await (await factory.SuperAdminClientAsync()).AdvanceAsync(order, "Confirmed", "Preparing");
        (await factory.ClientOf(friend).GroupAsync(group)).GetProperty("orderStatus").GetString().ShouldBe("Preparing");
        (await MineAsync(factory.ClientOf(friend), "?status=CheckedOut")).ShouldHaveSingleItem().GetProperty("status").GetString().ShouldBe("CheckedOut");
        await RefusedAsync(SetAsync(factory.ClientOf(friend), group, product, 2), GroupErrors.Closed);
    }

    /// <summary>AC 8, example 5 of B3b: two rewarded groups are allowed here, three are the limit.</summary>
    [Fact]
    public async Task AtTheLimit_EveryFriendReadsTheSameNotice()
    {
        var campaign = await CampaignAsync();
        var people = await factory.PeopleAsync(3);
        var clients = people.Select(p => factory.ClientOf(p)).ToList();
        var product = await ProductAsync(10_000);
        var group = await factory.FilledGroupAsync(campaign, (people[0], [(product, 3)]), (people[1], []), (people[2], []));
        async Task<Guid> RewardedAsync(int daysAgo) =>
            await factory.SeedGroupAsync(campaign, people[0].Id, DateTimeOffset.UtcNow.AddDays(-daysAgo), [new(Guid.CreateVersion7(), "Qualified")], "Granted");
        async Task<string?[]> NoticesAsync() => [.. (await Task.WhenAll(clients.Select(c => c.GroupAsync(group.Id)))).Select(v => v.GetProperty("noRewardText").GetString())];

        var oldest = await RewardedAsync(29);
        await RewardedAsync(5);
        (await NoticesAsync()).ShouldBe([null, null, null]); // one below, and nobody counts
        await RewardedAsync(1);
        (await NoticesAsync()).ShouldBe([null, Notice, Notice]); // at the limit, and nobody counts

        await OkAsync(SetAsync(clients[1], group.Id, product, 1));
        var organiser = await clients[0].GroupAsync(group.Id);
        organiser.GetProperty("organiserLimitReached").GetBoolean().ShouldBeTrue();
        organiser.GetProperty("reward").GetRawText().ShouldBe("""{"qualifyingMembers":1,"currentTier":null,"nextTier":null}""");
        organiser.GetProperty("totals").GetRawText().ShouldBe("""{"subtotal":40000,"estimatedTotal":40000}""");
        (await NoticesAsync()).ShouldBe([null, Notice, Notice]);
        var counting = await clients[1].GroupAsync(group.Id);
        Rows(counting)[1].GetProperty("qualification").GetProperty("status").GetString().ShouldBe("Qualifies");
        Nulls(counting).ShouldBe(["inviteUrl", "reward", "totals", "organiserLimitReached", "orderId", "orderStatus"]);
        (await clients[1].GetStringAsync($"{Url}/mine", Ct)).ShouldNotContain("noRewardText");
        (await OkAsync(SetAsync(clients[2], group.Id, product, 1))).GetProperty("noRewardText").GetString().ShouldBe(Notice);

        await factory.ExecuteAsync($"UPDATE gamification.group_orders SET closed_at = closed_at - interval '2 days', created_at = created_at - interval '2 days' WHERE id = '{oldest}'");
        (await NoticesAsync()).ShouldBe([null, null, null]);
        (await clients[0].GroupAsync(group.Id)).GetProperty("reward").GetProperty("currentTier").GetProperty("text").GetString().ShouldBe("خصم 8%");

        await RewardedAsync(1);
        await factory.MakeOverdueAsync(group.Id);
        (await NoticesAsync()).ShouldBe([null, null, null]);
    }

    /// <summary>B3d, done first 1: blocking the organiser takes the notice away only where the account is the only reason.</summary>
    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public async Task ABlockedOrganiser_DoesNotChangeTheNotice(int rewardedGroups, bool hasNotice)
    {
        var campaign = await CampaignAsync();
        var people = await factory.PeopleAsync(2);
        var group = await factory.FilledGroupAsync(campaign, (people[0], [(await ProductAsync(), 1)]), (people[1], []));
        for (var i = 1; i <= rewardedGroups; i++)
        {
            await factory.SeedGroupAsync(campaign, people[0].Id, DateTimeOffset.UtcNow.AddDays(-i), [new(Guid.CreateVersion7(), "Qualified")], "Granted");
        }

        async Task<string?> NoticeAsync() => (await factory.ClientOf(people[1]).GroupAsync(group.Id)).GetProperty("noRewardText").GetString();
        var expected = hasNotice ? Notice : null;

        (await NoticeAsync()).ShouldBe(expected);
        await factory.SetCustomerStatusAsync(people[0].Id, CustomerStatus.Blocked);
        (await NoticeAsync()).ShouldBe(expected);
        await factory.SetCustomerStatusAsync(people[0].Id, CustomerStatus.Active);
        (await NoticeAsync()).ShouldBe(expected);
    }

    /// <summary>B3d, done first 3 a and b: an open group goes on when its campaign is paused or ended (08 §2).</summary>
    [Theory]
    [InlineData("pause")]
    [InlineData("end")]
    public async Task AnOpenGroup_GoesOn_AfterItsCampaign(string action)
    {
        var (campaign, product) = (await CampaignAsync(), await ProductAsync());
        var people = await factory.PeopleAsync(2);
        var group = await factory.FilledGroupAsync(campaign, (people[0], [(product, 1)]), (people[1], [(product, 1)]));

        await (await factory.SuperAdminClientAsync()).CampaignActionOkAsync(campaign, action);

        foreach (var client in people.Select(p => factory.ClientOf(p)))
        {
            (await client.GroupAsync(group.Id)).GetProperty("status").GetString().ShouldBe("Open");
            (await OkAsync(SetAsync(client, group.Id, product, 2))).GetProperty("status").GetString().ShouldBe("Open");
            (await MineAsync(client, "?status=Open")).ShouldHaveSingleItem().GetProperty("id").GetGuid().ShouldBe(group.Id);
        }
    }

    /// <summary>B3d, done first 3 c.</summary>
    [Fact]
    public async Task ARemovedFriend_IsNotCounted_InTheListEither()
    {
        var people = await factory.PeopleAsync(3);
        var group = await factory.FilledGroupAsync(await CampaignAsync(), (people[0], [(await ProductAsync(), 1)]), (people[1], []), (people[2], []));
        var organiser = factory.ClientOf(people[0]);

        var view = await OkAsync(organiser.DeleteAsync($"{Url}/{group.Id}/members/{MemberId(await organiser.GroupAsync(group.Id), 1)}", Ct));

        view.GetProperty("memberCount").GetInt32().ShouldBe(1);
        (await MineAsync(organiser)).ShouldHaveSingleItem().GetProperty("memberCount").GetInt32().ShouldBe(1);
    }

    /// <summary>B3d, done first 3 d.</summary>
    [Fact]
    public async Task ASalePrice_CountsInTheRow_AsInTheTotals()
    {
        var people = await factory.PeopleAsync(2);
        var onSale = await (await factory.SuperAdminClientAsync()).NewVariantAsync(price: 10_000, salePrice: 8_000);
        var group = await factory.FilledGroupAsync(await CampaignAsync(), (people[0], [(await ProductAsync(20_000), 1)]), (people[1], [(onSale, 1)]));

        var view = await factory.ClientOf(people[0]).GroupAsync(group.Id);

        Rows(view).Select(r => r.Long("subtotal")).ShouldBe([20_000, 8_000]);
        view.GetProperty("totals").Long("subtotal").ShouldBe(28_000);
        var friend = Rows(view)[1].GetProperty("qualification");
        (friend.GetProperty("status").GetString(), friend.GetProperty("reasonText").GetString()).ShouldBe(("NotYet", "أضف منتجات بقيمة 20 جنيه أخرى"));
    }

    /// <summary>AC 9: A has 30,000 and B 10,000, so 5 % would be 2,000.</summary>
    [Theory]
    [InlineData(false, 2_500, "GroupSubtotal", true, 0, Note)] // not stackable: the promotion is worth more
    [InlineData(true, 3_000, "GroupSubtotal", true, 0, Note)] // the promotion uses up the cap of 30 %
    [InlineData(true, 1_000, "GroupSubtotal", true, 1_800, null)]
    [InlineData(true, 1_000, "OrganiserItemsSubtotal", false, 0, null)] // the organiser has nothing to discount
    public async Task TheNote_SaysWhyTheRewardIsZero(bool stackable, int promotion, string basis, bool organiserHasItems, long amount, string? note)
    {
        var people = await factory.PeopleAsync(2);
        var (dear, cheap) = (await ProductAsync(30_000), await ProductAsync(10_000));
        var campaign = await CampaignAsync(CampaignTestHelpers.Body().With("rules.stackable", stackable).With("rules.organiserReward.basis", basis));
        var group = await factory.FilledGroupAsync(campaign, (people[0], [(dear, 1)]), (people[1], [(cheap, 1)]));
        await (await factory.SuperAdminClientAsync()).LivePromotionAsync(PricingTestHelpers.PromotionBody(value: promotion));
        var client = factory.ClientOf(people[0]);

        var view = organiserHasItems ? await client.GroupAsync(group.Id) : await OkAsync(client.DeleteAsync($"{Url}/{group.Id}/items/{dear}", Ct));

        var tier = view.GetProperty("reward").GetProperty("currentTier");
        (tier.GetProperty("text").GetString(), tier.Long("estimatedAmount"), tier.GetProperty("noteText").GetString()).ShouldBe(("خصم 5%", amount, note));
    }

    /// <summary>AC 10. The title may change in a running campaign; the rules may not, and a group would not follow them.</summary>
    [Fact]
    public async Task TheTitle_IsThatOfNow_AndTheRulesThoseOfTheStart()
    {
        var admin = await factory.SuperAdminClientAsync();
        var campaign = await CampaignAsync();
        var people = await factory.PeopleAsync(1);
        var group = await factory.FilledGroupAsync(campaign, (people[0], [(await ProductAsync(), 1)]));
        var client = factory.ClientOf(people[0]);
        var before = (await client.GroupAsync(group.Id)).GetProperty("campaign");

        var (stored, version) = await admin.GetCampaignAsync(campaign);
        (await admin.PutCampaignAsync(campaign, stored.ToRequest().With("title", "عنوان جديد"), version)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await factory.ExecuteAsync($"UPDATE gamification.campaigns SET rules = jsonb_set(jsonb_set(rules, '{{group,maxMembers}}', '9'), '{{participation,minMemberSubtotal}}', '1') WHERE id = '{campaign}'");

        var after = await client.GroupAsync(group.Id);
        (before.GetProperty("title").GetString(), after.GetProperty("campaign").GetProperty("title").GetString()).ShouldBe(("اطلب مع صحابك", "عنوان جديد"));
        (await MineAsync(client)).ShouldHaveSingleItem().GetProperty("campaignTitle").GetString().ShouldBe("عنوان جديد");
        after.GetProperty("maxMembers").GetInt32().ShouldBe(5);
        after.GetProperty("campaign").GetProperty("participationRuleText").GetString().ShouldBe(before.GetProperty("participationRuleText").GetString());
    }

    /// <summary>AC 12. Without the setting it is <c>null</c>, which the other tests see.</summary>
    [Theory]
    [InlineData("https://join.zebda.test")]
    [InlineData("https://join.zebda.test/")]
    public async Task TheInviteLink_HasTheConfiguredAddress(string address)
    {
        await using var host = factory.WithWebHostBuilder(b => b.UseSetting("Gamification:InviteBaseUrl", address));
        var people = await factory.PeopleAsync(1);
        var group = await factory.FilledGroupAsync(await CampaignAsync(), (people[0], [(await ProductAsync(), 1)]));

        (await host.SameUser(factory.ClientOf(people[0])).GroupAsync(group.Id)).GetProperty("inviteUrl").GetString().ShouldBe($"https://join.zebda.test/g/{group.InviteCode}");
    }

    [Theory]
    [InlineData("zebda.test")]
    [InlineData("https://zebda.test/?utm=1")]
    public async Task AWrongInviteAddress_StopsTheStart(string address)
    {
        await using var host = factory.WithWebHostBuilder(b => b.UseSetting("Gamification:InviteBaseUrl", address));

        Should.Throw<Exception>(() => host.Server).ToString().ShouldContain("Gamification:InviteBaseUrl");
    }

    /// <summary>AC 14: a client that lost the answer sends the request again.</summary>
    [Fact]
    public async Task EveryCommand_CanBeSentTwice()
    {
        var people = await factory.PeopleAsync(3);
        var (organiser, friend, other) = (factory.ClientOf(people[0]), factory.ClientOf(people[1]), factory.ClientOf(people[2]));
        var campaign = await CampaignAsync();
        var product = await ProductAsync();
        await organiser.SetItemOkAsync(product, 1);

        var created = await OkAsync(CreateAsync(organiser, campaign), HttpStatusCode.Created);
        var id = created.GetProperty("id").GetGuid();
        (await RefusedAsync(CreateAsync(organiser, campaign), GroupErrors.AlreadyOpen)).GetProperty("groupOrderId").GetGuid().ShouldBe(id);

        var group = await factory.LoadGroupAsync(id);
        (await factory.JoinGroupAsync(people[1], group)).Code().ShouldBe("ok");
        (await factory.JoinGroupAsync(people[2], group)).Code().ShouldBe("ok");
        async Task TwiceAsync(int newEvents, Func<Task<HttpResponseMessage>> call)
        {
            var before = (await factory.EventsAsync(id)).Count;
            await OkAsync(call());
            await OkAsync(call());
            (await factory.EventsAsync(id)).Count.ShouldBe(before + newEvents);
        }

        await TwiceAsync(1, () => SetAsync(friend, id, product, 2));
        await TwiceAsync(1, () => friend.DeleteAsync($"{Url}/{id}/items/{product}", Ct));
        await OkAsync(SetAsync(friend, id, product, 1));
        var member = MemberId(await organiser.GroupAsync(id), 1);
        await TwiceAsync(1, () => organiser.DeleteAsync($"{Url}/{id}/members/{member}/items/{product}", Ct));
        await TwiceAsync(1, () => organiser.DeleteAsync($"{Url}/{id}/members/{member}", Ct));
        await TwiceAsync(0, () => organiser.DeleteAsync($"{Url}/{id}/members/{member}/items/{product}", Ct));

        (await other.PostAsync($"{Url}/{id}/leave", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await RefusedAsync(other.PostAsync($"{Url}/{id}/leave", null, Ct), GroupErrors.NotFound);
        (await organiser.PostAsync($"{Url}/{id}/cancel", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await RefusedAsync(organiser.PostAsync($"{Url}/{id}/cancel", null, Ct), GroupErrors.Closed);
        (await factory.EventsAsync(id)).Select(e => e.Split(' ')[0]).ShouldBe(
            ["GroupCreated", "MemberJoined", "MemberJoined", "ItemsChanged", "ItemsChanged", "ItemsChanged", "ItemsChanged", "MemberRemoved", "MemberLeft", "Cancelled"]);
    }

    /// <summary>Newest first, by the time of creation and then by id; other people's groups are not in it.</summary>
    [Fact]
    public async Task Mine_IsPagedAndFiltered()
    {
        var (me, organiser, friend) = (await factory.PersonAsync("منى سامي"), await factory.PersonAsync("خالد فؤاد"), await factory.PersonAsync());
        var client = factory.ClientOf(me);
        var own = await factory.OpenGroupAsync(me, await CampaignAsync());
        (await factory.JoinGroupAsync(friend, own)).Code().ShouldBe("ok");
        (await factory.LeaveGroupAsync(friend, own)).Code().ShouldBe("ok");
        var joined = await factory.OpenGroupAsync(organiser, await CampaignAsync());
        (await factory.JoinGroupAsync(me, joined)).Code().ShouldBe("ok");
        (await factory.JoinGroupAsync(friend, joined)).Code().ShouldBe("ok");
        var cancelled = await factory.OpenGroupAsync(me, await CampaignAsync());
        (await factory.CancelGroupAsync(me, cancelled)).Code().ShouldBe("ok");
        await factory.OpenGroupAsync(friend, await CampaignAsync());
        await factory.ExecuteAsync($"UPDATE gamification.group_orders SET created_at = '2026-12-20T10:00:00Z' WHERE id IN ('{own.Id}', '{joined.Id}'); UPDATE gamification.group_orders SET created_at = '2026-12-19T10:00:00Z' WHERE id = '{cancelled.Id}'");
        Guid[] sameTime = [.. new[] { own.Id, joined.Id }.OrderByDescending(id => id.ToString(), StringComparer.Ordinal)];

        var page = await OkAsync(client.GetAsync($"{Url}/mine", Ct));

        page.EnumerateObject().Where(p => p.Name != "items").Select(p => (p.Name, p.Value.GetInt32())).ShouldBe([("page", 1), ("pageSize", 20), ("totalCount", 3)]);
        var items = page.GetProperty("items").EnumerateArray().ToList();
        items.Select(i => i.GetProperty("id").GetGuid()).ShouldBe([.. sameTime, cancelled.Id]);
        items[0].EnumerateObject().Select(p => p.Name).ShouldBe(["id", "campaignTitle", "organiserFirstName", "viewerRole", "status", "memberCount", "expiresAt", "secondsRemaining", "createdAt"]);
        var byId = items.ToDictionary(i => i.GetProperty("id").GetGuid());
        (string?, string?, string?, int) Of(Guid id) => (
            byId[id].GetProperty("organiserFirstName").GetString(), byId[id].GetProperty("viewerRole").GetString(), byId[id].GetProperty("status").GetString(), byId[id].GetProperty("memberCount").GetInt32());
        Of(own.Id).ShouldBe(("منى", "Organiser", "Open", 0));
        Of(joined.Id).ShouldBe(("خالد", "Member", "Open", 2));
        Of(cancelled.Id).ShouldBe(("منى", "Organiser", "Cancelled", 0));
        byId[own.Id].GetProperty("secondsRemaining").GetInt32().ShouldBeInRange(7_000, 7_200);
        byId[cancelled.Id].GetProperty("secondsRemaining").GetInt32().ShouldBe(0);

        (await MineAsync(client, "?page=2&pageSize=2")).Select(i => i.GetProperty("id").GetGuid()).ShouldBe([cancelled.Id]);
        (await MineAsync(client, "?page=2147483647&pageSize=100")).ShouldBeEmpty();
        (await MineAsync(client, "?status=open")).Count.ShouldBe(2);
        (await MineAsync(client, "?status=Cancelled")).Select(i => i.GetProperty("id").GetGuid()).ShouldBe([cancelled.Id]);
        (await MineAsync(client, "?status=CheckedOut")).ShouldBeEmpty();
    }

    /// <summary>
    /// B3d, done first 2: the filters say the same as <see cref="GroupOrder.StatusAt(GroupOrderStatus, DateTimeOffset, DateTimeOffset)"/>,
    /// also for a group the job has closed and at exactly <c>expiresAt</c>, and the total counts only what the filter leaves.
    /// </summary>
    [Fact]
    public async Task Mine_FiltersByTheStatusOfNow()
    {
        var me = await factory.PersonAsync();
        var (stored, ending, open) = (
            await factory.OpenGroupAsync(me, await CampaignAsync()), await factory.OpenGroupAsync(me, await CampaignAsync()), await factory.OpenGroupAsync(me, await CampaignAsync()));
        await factory.ExecuteAsync(
            $"""
            UPDATE gamification.group_orders SET status = 'Expired', closed_at = now() WHERE id = '{stored.Id}';
            UPDATE gamification.group_orders SET expires_at = '{ending.ExpiresAt.AddMinutes(-10):O}' WHERE id = '{ending.Id}';
            """);
        var end = (await factory.LoadGroupAsync(ending.Id)).ExpiresAt;
        async Task<(Guid[] Ids, int Total)> ListAsync(GroupOrderStatus? status, DateTimeOffset now)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var page = await scope.ServiceProvider.GetRequiredService<IGroupViewReader>().ListMineAsync(me.Id, status, now, 1, 20, Ct);
            page.Items.ShouldAllBe(g => status == null || GroupOrder.StatusAt(g.Status, g.ExpiresAt, now) == status);
            return ([.. page.Items.Select(g => g.Id).Order()], page.TotalCount);
        }

        static void ShouldList((Guid[] Ids, int Total) page, params Guid[] expected)
        {
            page.Ids.ShouldBe(expected.Order());
            page.Total.ShouldBe(expected.Length);
        }

        ShouldList(await ListAsync(null, end), stored.Id, ending.Id, open.Id);
        ShouldList(await ListAsync(GroupOrderStatus.Expired, end), stored.Id, ending.Id);
        ShouldList(await ListAsync(GroupOrderStatus.Open, end), open.Id);
        ShouldList(await ListAsync(GroupOrderStatus.Expired, end.AddMicroseconds(-1)), stored.Id);
        ShouldList(await ListAsync(GroupOrderStatus.Open, end.AddMicroseconds(-1)), ending.Id, open.Id);
    }

    [Theory]
    [InlineData("status=Closed", "status")]
    [InlineData("status=1", "status")]
    [InlineData("page=0", "page")]
    [InlineData("pageSize=101", "pageSize")]
    public async Task Mine_NamesAWrongParameter(string query, string field)
    {
        var response = await (await factory.CustomerClientAsync()).GetAsync($"{Url}/mine?{query}", Ct);

        (await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed")).GetProperty("errors").EnumerateObject().Select(e => e.Name).ShouldBe([field]);
    }

    /// <summary>
    /// The number of queries stays the same, and none of them locks or writes. The group is locked by somebody else here, as during a
    /// checkout, so a reader that locks would wait.
    /// </summary>
    [Fact]
    public async Task Reading_IsAFixedNumberOfQueries_WithoutALock()
    {
        var counter = new CommandCounter();
        await using var host = factory.HostWith(s => s.ConfigureDbContext<ZebdaDbContext>(o => o.AddInterceptors(counter)));
        var people = await factory.PeopleAsync(6);
        var products = new List<Guid>();
        for (var i = 0; i < 6; i++)
        {
            products.Add(await ProductAsync(5_000));
        }

        var small = await factory.FilledGroupAsync(await CampaignAsync(), (people[0], [(products[0], 1)]), (people[5], [(products[0], 1)]));
        var organiser = host.SameUser(factory.ClientOf(people[0]));
        async Task<int> CountAsync(HttpClient client, string path)
        {
            counter.Statements.Clear();
            (await client.GetAsync(Url + path, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
            counter.Statements.ShouldAllBe(s => !s.Contains("FOR UPDATE") && !s.Contains("INSERT") && !s.Contains("UPDATE") && !s.Contains("DELETE"));
            return counter.Statements.Count;
        }

        await CountAsync(organiser, $"/{small.Id}"); // fills the caches
        var (one, mine) = (await CountAsync(organiser, $"/{small.Id}"), await CountAsync(organiser, "/mine"));

        var large = await factory.FilledGroupAsync(
            await CampaignAsync(), [(people[0], [.. products.Select(p => (p, 2))]), .. people.Skip(1).Select(p => (p, products.Take(4).Select(v => (v, 1)).ToArray()))]);
        for (var i = 0; i < 3; i++)
        {
            await factory.OpenGroupAsync(people[0], await CampaignAsync());
        }

        await using var other = new NpgsqlConnection(factory.ConnectionString);
        await other.OpenAsync(Ct);
        await using var transaction = await other.BeginTransactionAsync(Ct);
        await using (var command = new NpgsqlCommand("SELECT 1 FROM gamification.group_orders FOR UPDATE", other, transaction))
        {
            await command.ExecuteNonQueryAsync(Ct);
        }

        (await CountAsync(organiser, $"/{large.Id}").WaitAsync(TimeSpan.FromSeconds(30), Ct)).ShouldBe(one);
        (await CountAsync(host.SameUser(factory.ClientOf(people[3])), $"/{large.Id}").WaitAsync(TimeSpan.FromSeconds(30), Ct)).ShouldBe(one);
        (await CountAsync(organiser, "/mine").WaitAsync(TimeSpan.FromSeconds(30), Ct)).ShouldBe(mine);
    }

    /// <summary>Rule 1: the change is saved, but the caller is out before the group is read. The answer must not show a group of others.</summary>
    [Fact]
    public async Task WhoIsRemovedMeanwhile_GetsNoView()
    {
        var people = await factory.PeopleAsync(2);
        var product = await ProductAsync();
        var group = await factory.FilledGroupAsync(await CampaignAsync(), (people[0], [(product, 1)]), (people[1], []));
        await using var host = factory.HostWith(s => s.Decorate<IGroupDataReader>((_, inner) => new RemovesFirst(inner, () =>
            factory.ExecuteAsync($"UPDATE gamification.group_order_members SET status = 'Removed', left_at = now() WHERE group_order_id = '{group.Id}' AND customer_id = '{people[1].Id}'"))));

        await RefusedAsync(SetAsync(host.SameUser(factory.ClientOf(people[1])), group.Id, product, 2), GroupErrors.NotFound);

        (await factory.LoadGroupAsync(group.Id)).Items.Select(i => i.Quantity).ShouldBe([1, 2], ignoreOrder: true);
    }

    private sealed class RemovesFirst(IGroupDataReader inner, Func<Task> remove) : IGroupDataReader
    {
        public async Task<GroupData?> LoadAsync(Guid groupOrderId, DateTimeOffset now, CancellationToken cancellationToken)
        {
            await remove();
            return await inner.LoadAsync(groupOrderId, now, cancellationToken);
        }
    }
}
