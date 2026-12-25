using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Serilog.Events;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Gamification.Evaluation;
using Zebda.Domain.Gamification.Groups;
using static Zebda.Api.IntegrationTests.Gamification.GroupTestHelpers;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>
/// P5 B3c and B3d AC 3: the raw text of every answer, so also a field nobody thought of is found. Each forbidden value is unique, and the
/// people typed their phone number as their name.
/// </summary>
[Collection(ApiCollection.Name)]
public class GroupOrderPrivacyTests(ZebdaApiFactory factory)
{
    private const int Stock = 731;
    private const long Credit = 864_213;
    private const long PriceOfA = 31_117;
    private const long PriceOfB = 17_239;
    private const long PriceOfC = 4_519;
    private const string IpOfA = "198.51.100.201";
    private const string IpOfB = "198.51.100.202";

    /// <summary>What a view may contain (06 §2.6). A new field fails here until somebody decides who may see it.</summary>
    private static readonly string[] ViewFields =
    [
        "id", "status", "inviteCode", "inviteUrl", "expiresAt", "secondsRemaining", "campaign", "campaign.id", "campaign.title", "campaign.participationRuleText",
        "campaign.rewardText", "campaign.inviteeRewardText", "organiser", "organiser.firstName", "viewerRole", "viewerMemberId", "canManage", "memberCount", "maxMembers",
        "members", "members.memberId", "members.firstName", "members.role", "members.itemCount", "members.joinedVia", "members.subtotal", "members.qualification",
        "members.qualification.status", "members.qualification.reasonText", "members.items", "members.items.variantId", "members.items.productId", "members.items.productName",
        "members.items.variantName", "members.items.imageUrl", "members.items.quantity", "members.items.unitPrice", "members.items.unitSalePrice", "members.items.lineSubtotal",
        "members.items.availability", "members.items.maxPerOrder", "members.items.issue", "members.items.issue.code", "members.items.issue.message", "reward",
        "reward.qualifyingMembers", "reward.currentTier", "reward.currentTier.qualifyingMembers", "reward.currentTier.text", "reward.currentTier.estimatedAmount",
        "reward.currentTier.kind", "reward.currentTier.noteText", "reward.nextTier", "reward.nextTier.qualifyingMembers", "reward.nextTier.text", "reward.nextTier.membersNeeded",
        "totals", "totals.subtotal", "totals.estimatedTotal", "organiserLimitReached", "noRewardText", "orderId", "orderStatus",
    ];

    private static readonly string[] MineFields =
    [
        "items", "items.id", "items.campaignTitle", "items.organiserFirstName", "items.viewerRole", "items.status", "items.memberCount", "items.expiresAt",
        "items.secondsRemaining", "items.createdAt", "page", "pageSize", "totalCount",
    ];

    private static readonly string[] InviteFields =
    [
        "status", "organiserFirstName", "campaignTitle", "participationRuleText", "rewardText", "inviteeRewardText", "memberCount", "isFull", "expiresAt", "secondsRemaining",
    ];

    private static readonly string[] CampaignFields =
    [
        "id", "title", "description", "bannerUrl", "participationRuleText", "tiers", "tiers.qualifyingMembers", "tiers.text", "inviteeRewardText", "joinWindowMinutes", "maxMembers", "endsAt",
    ];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Answer(string Name, HttpStatusCode Status, string Text);

    /// <summary>The own phone number as the full name, written as <paramref name="format"/>.</summary>
    private async Task<GroupPerson> NamedByPhoneAsync(string? deviceId, Func<string, string> format)
    {
        var session = await factory.SignInCustomerAsync(deviceId: deviceId);
        (await factory.Client(session.AccessToken).PutAsJsonAsync("/api/v1/me", new { fullName = format(session.Phone) }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return new(session);
    }

    private static IEnumerable<string> Fields(JsonElement element, string path = "") => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().SelectMany(p => Fields(p.Value, path.Length == 0 ? p.Name : $"{path}.{p.Name}").Prepend(path.Length == 0 ? p.Name : $"{path}.{p.Name}")),
        JsonValueKind.Array => element.EnumerateArray().SelectMany(e => Fields(e, path)),
        _ => [],
    };

    private static async Task<Answer> AskAsync(string name, Task<HttpResponseMessage> call)
    {
        var response = await call;
        return new(name, response.StatusCode, await response.Content.ReadAsStringAsync(Ct));
    }

    /// <summary>
    /// A organises with credit, B shares A's phone and may not count, C counts and is new in the group. Every endpoint of this part is
    /// called by the organiser and by a friend, also so that it refuses.
    /// </summary>
    [Fact]
    public async Task NoAnswer_AndNoLog_ContainsWhatNobodyMaySee()
    {
        var admin = await factory.SuperAdminClientAsync();
        var a = await NamedByPhoneAsync(null, phone => phone);
        var b = await NamedByPhoneAsync(a.Session.DeviceId, phone => $"سارة {phone}");
        var c = await NamedByPhoneAsync(null, phone => $"{phone[..3]} {phone[3..7]} {phone[7..]}");
        var campaign = await admin.CampaignInAsync("Active");
        var (ofA, ofB, ofC) = (await admin.NewVariantAsync(Stock, PriceOfA), await admin.NewVariantAsync(Stock, PriceOfB), await admin.NewVariantAsync(Stock, PriceOfC));
        await factory.GiveCreditAsync(a.Id, Credit);
        var logged = factory.Logs.Events.Count;

        var (clientA, clientB, clientC) = (factory.ClientOf(a, IpOfA), factory.ClientOf(b, IpOfB), factory.ClientOf(c, IpOfB));
        await clientA.SetItemOkAsync(ofA, 1);
        List<Answer> ofOrganiser = [await AskAsync("A creates", clientA.PostAsJsonAsync(Url, new { campaignId = campaign }, Ct))];
        ofOrganiser[0].Status.ShouldBe(HttpStatusCode.Created, ofOrganiser[0].Text);
        var id = JsonDocument.Parse(ofOrganiser[0].Text).RootElement.GetProperty("id").GetGuid();
        var group = await factory.LoadGroupAsync(id);
        (await factory.JoinGroupAsync(b, group, IpOfB)).Code().ShouldBe("ok");
        (await factory.JoinGroupAsync(c, group, IpOfB)).Code().ShouldBe("ok");
        var members = (await factory.LoadGroupAsync(id)).Members;
        var (memberA, memberB) = (members.Single(m => m.CustomerId == a.Id).Id, members.Single(m => m.CustomerId == b.Id).Id);
        Task<HttpResponseMessage> Set(HttpClient client, Guid variant, int quantity) => client.PutAsJsonAsync($"{Url}/{id}/items/{variant}", new { quantity }, Ct);

        List<Answer> ofFriendB =
        [
            await AskAsync("B adds", Set(clientB, ofB, 1)),
            await AskAsync("B adds and removes", Set(clientB, ofA, 1)),
            await AskAsync("B removes", clientB.DeleteAsync($"{Url}/{id}/items/{ofA}", Ct)),
            await AskAsync("B reads", clientB.GetAsync($"{Url}/{id}", Ct)),
            await AskAsync("B lists", clientB.GetAsync($"{Url}/mine", Ct)),
            await AskAsync("B spends too much", Set(clientB, ofB, 6)),
            await AskAsync("B starts another group", clientB.PostAsJsonAsync(Url, new { campaignId = campaign }, Ct)),
            await AskAsync("B removes a member", clientB.DeleteAsync($"{Url}/{id}/members/{memberB}", Ct)),
            await AskAsync("B removes an item of A", clientB.DeleteAsync($"{Url}/{id}/members/{memberA}/items/{ofC}", Ct)),
            await AskAsync("B cancels", clientB.PostAsync($"{Url}/{id}/cancel", null, Ct)),
        ];
        List<Answer> ofFriendC = [await AskAsync("C adds", Set(clientC, ofC, 3)), await AskAsync("C reads", clientC.GetAsync($"{Url}/{id}", Ct)), await AskAsync("C lists", clientC.GetAsync($"{Url}/mine", Ct))];
        ofOrganiser.AddRange(
        [
            await AskAsync("A reads", clientA.GetAsync($"{Url}/{id}", Ct)),
            await AskAsync("A lists", clientA.GetAsync($"{Url}/mine", Ct)),
            await AskAsync("A changes", Set(clientA, ofA, 2)),
            await AskAsync("A adds more than the stock", Set(clientA, ofA, Stock + 1)),
            await AskAsync("A starts again", clientA.PostAsJsonAsync(Url, new { campaignId = campaign }, Ct)),
            await AskAsync("A leaves", clientA.PostAsync($"{Url}/{id}/leave", null, Ct)),
        ]);
        ofFriendC.Add(await AskAsync("C leaves", clientC.PostAsync($"{Url}/{id}/leave", null, Ct)));
        ofOrganiser.AddRange(
        [
            await AskAsync("A removes an item of B", clientA.DeleteAsync($"{Url}/{id}/members/{memberB}/items/{ofB}", Ct)),
            await AskAsync("A removes the own item", clientA.DeleteAsync($"{Url}/{id}/items/{ofA}", Ct)),
            await AskAsync("A removes B", clientA.DeleteAsync($"{Url}/{id}/members/{memberB}", Ct)),
            await AskAsync("B is out", clientB.GetAsync($"{Url}/{id}", Ct)),
            await AskAsync("A cancels", clientA.PostAsync($"{Url}/{id}/cancel", null, Ct)),
            await AskAsync("A reads the cancelled group", clientA.GetAsync($"{Url}/{id}", Ct)),
        ]);

        List<Answer> all = [.. ofOrganiser, .. ofFriendB, .. ofFriendC];
        all.Where(x => (int)x.Status >= 400).Select(x => x.Name).ShouldBe(
            ["A adds more than the stock", "A starts again", "A leaves", "B is out", "B spends too much", "B starts another group", "B removes a member", "B removes an item of A", "B cancels"]);
        var forbidden = await ForbiddenAsync([a, b, c], members);
        foreach (var answer in all)
        {
            ShouldNotContain(answer.Name, answer.Text, forbidden);
            if (answer.Status is HttpStatusCode.OK or HttpStatusCode.Created)
            {
                var allowed = answer.Name.EndsWith("lists", StringComparison.Ordinal) ? MineFields : ViewFields;
                Fields(JsonDocument.Parse(answer.Text).RootElement).Except(allowed).ShouldBeEmpty(answer.Name);
            }
        }

        // The organiser's own name is a phone number, and so is C's; B typed a name before it.
        var whole = JsonDocument.Parse(ofOrganiser.Single(x => x.Name == "A reads").Text).RootElement;
        whole.GetProperty("members").EnumerateArray().Select(m => m.GetProperty("firstName").GetString()).ShouldBe(["صاحب الطلب", "سارة", "صديق"]);

        // A friend: neither the goods, nor a sum, nor the result of another person. The invite code and the prices of the own lines are fine.
        foreach (var answer in ofFriendB)
        {
            var allowedOnce = answer.Name == "B adds and removes" ? [ofA.ToString(), PriceOfA.ToString("D", null)] : Array.Empty<string>();
            ShouldNotContain(answer.Name, answer.Text, ((string[])[ofA.ToString(), ofC.ToString(), $"{PriceOfA}", $"{PriceOfC}", $"{PriceOfC * 3}", "NotYet", "Qualifies\""]).Except(allowedOnce));
        }

        foreach (var answer in ofFriendC)
        {
            ShouldNotContain(answer.Name, answer.Text, [ofA.ToString(), ofB.ToString(), $"{PriceOfA}", $"{PriceOfB}", $"{PriceOfA + PriceOfB}", $"{PriceOfA + PriceOfB + (PriceOfC * 3)}", "NotEligible", "خصم 5%\""]);
        }

        // Logs: also nothing that a person of the group may see but an operator does not need.
        string[] names = ["سارة", "صاحب الطلب"];
        var events = factory.Logs.Events.Skip(logged).ToList();
        events.ShouldNotBeEmpty();
        foreach (var entry in events)
        {
            ShouldNotContain(entry.MessageTemplate.Text, Everything(entry), [.. forbidden, .. names, group.InviteCode, IpOfA, IpOfB]);
        }
    }

    /// <summary>
    /// P5 B3d AC 3: an invite, for a guest and for the person who joins with it, the campaigns and the home page. A friend is in the group
    /// already, and only the people of the group may know the name.
    /// </summary>
    [Fact]
    public async Task AnInvite_ContainsWhatEverybodyMaySee()
    {
        var admin = await factory.SuperAdminClientAsync();
        var a = await NamedByPhoneAsync(null, phone => phone);
        var b = await NamedByPhoneAsync(a.Session.DeviceId, phone => $"سارة {phone}");
        var c = await NamedByPhoneAsync(null, phone => phone);
        var (ofA, ofB) = (await admin.NewVariantAsync(Stock, PriceOfA), await admin.NewVariantAsync(Stock, PriceOfB));
        await factory.GiveCreditAsync(a.Id, Credit);
        var group = await factory.FilledGroupAsync(await admin.CampaignInAsync("Active"), (a, [(ofA, 1)]), (b, [(ofB, 1)]));
        var logged = factory.Logs.Events.Count;
        var invite = $"{Url}/invite/{group.InviteCode}";
        var (guest, clientC) = (factory.Client(ip: IpOfA), factory.ClientOf(c, IpOfB));

        List<Answer> previews = [await AskAsync("a guest opens the invite", guest.GetAsync(invite, Ct)), await AskAsync("C opens the invite", clientC.GetAsync(invite, Ct))];
        List<Answer> joined = [await AskAsync("C joins", clientC.PostAsync($"{invite}/join", null, Ct))];
        List<Answer> others =
        [
            await AskAsync("C joins again", clientC.PostAsync($"{invite}/join", null, Ct)), await AskAsync("a guest joins", guest.PostAsync($"{invite}/join", null, Ct)),
            await AskAsync("the campaigns", guest.GetAsync("/api/v1/campaigns/active", Ct)), await AskAsync("the campaigns for C", clientC.GetAsync("/api/v1/campaigns/active", Ct)),
            await AskAsync("the home page", guest.GetAsync("/api/v1/home", Ct)), await AskAsync("the home page for C", clientC.GetAsync("/api/v1/home", Ct)),
        ];
        previews.Add(await AskAsync("the new member opens the invite", clientC.GetAsync(invite, Ct)));

        List<Answer> all = [.. previews, .. joined, .. others];
        all.Select(x => (int)x.Status).ShouldBe([200, 200, 200, 200, 409, 401, 200, 200, 200, 200]);
        var forbidden = await ForbiddenAsync([a, b, c], (await factory.LoadGroupAsync(group.Id)).Members);
        all.ForEach(answer => ShouldNotContain(answer.Name, answer.Text, forbidden));

        // The preview: no name of a friend, no goods and no sum; the ids of the people and of the group are not for guests.
        var members = (await factory.LoadGroupAsync(group.Id)).Members;
        foreach (var answer in previews)
        {
            Fields(JsonDocument.Parse(answer.Text).RootElement).ShouldBe(InviteFields);
            ShouldNotContain(answer.Name, answer.Text, ["سارة", ofA.ToString(), ofB.ToString(), $"{PriceOfA}", $"{PriceOfB}", $"{PriceOfA + PriceOfB}", group.Id.ToString(), .. members.Select(m => m.Id.ToString())]);
            JsonDocument.Parse(answer.Text).RootElement.GetProperty("organiserFirstName").GetString().ShouldBe("صاحب الطلب");
        }

        // Who joins gets the view of a member: the others are a name, a role and a number of lines.
        var view = JsonDocument.Parse(joined[0].Text).RootElement;
        Fields(view).Except(ViewFields).ShouldBeEmpty();
        ShouldNotContain("C joins", joined[0].Text, [ofA.ToString(), ofB.ToString(), $"{PriceOfA}", $"{PriceOfB}", $"{PriceOfA + PriceOfB}", "NotEligible"]);
        Rows(view).Select(r => (r.GetProperty("firstName").GetString(), r.GetProperty("itemCount").GetInt32())).ShouldBe([("صاحب الطلب", 1), ("سارة", 1), ("صديق", 0)]);
        Rows(view).Take(2).ShouldAllBe(r => Nulls(r).SequenceEqual(new[] { "joinedVia", "subtotal", "qualification", "items" }));

        foreach (var answer in others.Where(x => x.Status == HttpStatusCode.OK))
        {
            var fields = Fields(JsonDocument.Parse(answer.Text).RootElement).Distinct();
            (answer.Name.Contains("home", StringComparison.Ordinal) ? fields.Where(f => f.StartsWith("campaigns.", StringComparison.Ordinal)).Select(f => f["campaigns.".Length..]) : fields)
                .ShouldBe(CampaignFields);
        }

        foreach (var entry in factory.Logs.Events.Skip(logged))
        {
            ShouldNotContain(entry.MessageTemplate.Text, Everything(entry), [.. forbidden, "سارة", "صاحب الطلب", group.InviteCode, IpOfA, IpOfB]);
        }
    }

    /// <summary>Phones in every form, ids, devices, addresses, stock, credit and the codes of the decision.</summary>
    private async Task<List<string>> ForbiddenAsync(IReadOnlyList<GroupPerson> people, IReadOnlyList<GroupOrderMember> members)
    {
        var values = new List<string>
        {
            Stock.ToString("D", null), Credit.ToString("D", null), IpOfA, IpOfB, "customerId", "deviceHash", "joinIp", "stockQty", "creditAvailable", "isNewCustomer",
        };
        foreach (var person in people)
        {
            var local = person.Session.Phone;
            values.AddRange([local, local[1..], IdentityTestHelpers.ToE164(local), local[^4..] + "\"", person.Id.ToString(), person.Id.ToString("N"), person.SessionId.ToString(), person.Session.DeviceId, person.Session.AccessToken, person.Session.RefreshToken]);
            values.AddRange(await factory.QueryAsync(
                $"SELECT encode(device_id_hash, 'hex'), encode(device_id_hash, 'base64') FROM identity.customer_devices WHERE customer_id = '{person.Id}'", r => $"{r.GetString(0)} {r.GetString(1)}") is { Count: > 0 } hashes
                    ? hashes.SelectMany(h => h.Split(' ')).SelectMany(h => (string[])[h, h.ToUpperInvariant()])
                    : throw new InvalidOperationException("Every person here has a phone."));
        }

        values.AddRange(members.Select(m => m.JoinDeviceHash).OfType<string>());

        // The reasons, in the case of a value: organiserLimitReached is a field. A status text must never say which check failed.
        values.AddRange(Enum.GetNames<DisqualificationReason>());
        values.AddRange(Enum.GetNames<NoRewardReason>());
        values.AddRange(Enum.GetNames<FraudSignalType>());
        return [.. values.Distinct()];
    }

    private static void ShouldNotContain(string where, string text, IEnumerable<string> forbidden) =>
        forbidden.Where(value => Contains(text, value)).ShouldBeEmpty($"{where}: {text}");

    /// <summary>A short number counts only when it stands alone, so the stock is not found inside an id, a price or a duration.</summary>
    private static bool Contains(string text, string value) =>
        value.TrimEnd('"') is { Length: <= 6 } number && number.All(char.IsAsciiDigit)
            ? Regex.IsMatch(text, $@"(?<![0-9A-Za-z.-]){value}(?![0-9A-Za-z-]|\.\d)")
            : text.Contains(value, StringComparison.Ordinal);

    /// <summary>The search of this class: what it must find, and chance matches it must not report.</summary>
    [Theory]
    [InlineData("{\"stock\":731}", "731", true)]
    [InlineData("متاح 731 قطعة فقط", "731", true)]
    [InlineData("in 146.731 ms, in 731.25 ms, 01a2a75fa53b731fbf14ad0fa64f36c4, 01a2a75f-0731-79a1-9535-e571196a0731", "731", false)]
    [InlineData("{\"name\":\"•••5678\"}", "5678\"", true)]
    [InlineData("{\"id\":\"01a2a75f-99f5-79a1-9535-e571196a5678\"}", "5678\"", false)]
    [InlineData("+201012345678", "1012345678", true)]
    public void TheSearch_FindsWhatStandsAlone(string text, string value, bool found) => Contains(text, value).ShouldBe(found);

    private static string Everything(LogEvent entry) =>
        string.Join(' ', entry.Properties.Select(p => $"{p.Key}={p.Value}").Prepend(entry.RenderMessage(null)).Append(entry.Exception?.ToString()));
}
