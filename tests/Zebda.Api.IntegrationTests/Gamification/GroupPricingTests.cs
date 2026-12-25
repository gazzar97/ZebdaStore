using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Gamification.Groups;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Gamification.Evaluation;
using Zebda.Domain.Gamification.Groups;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Persistence;
using DiscountSource = Zebda.Application.Pricing.Contracts.DiscountSource;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>P5 B3b: the worked examples and facts through the real tables, calculator and pricing engine (cap 30 %, delivery 2,500, free from 50,000).</summary>
[Collection(ApiCollection.Name)]
public class GroupPricingTests(ZebdaApiFactory factory) : IAsyncLifetime
{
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

    private async Task<Guid> CampaignAsync(JsonObject? body = null) => await (await factory.SuperAdminClientAsync()).CampaignInAsync("Active", body);

    private async Task<Guid> ProductAsync(long price, int stock = 100) => await (await factory.SuperAdminClientAsync()).NewVariantAsync(stock, price);

    private Task<GroupOrder> GroupAsync(Guid campaign, params (GroupPerson Person, (Guid Variant, int Quantity)[] Items)[] people) =>
        factory.FilledGroupAsync(campaign, people);

    private async Task<GroupPerson> OnTheDeviceOfAsync(GroupPerson owner) => new(await factory.SignInCustomerAsync(deviceId: owner.Session.DeviceId));

    private Task SeenAsync(GroupPerson person, DateTimeOffset at) =>
        factory.ExecuteAsync($"UPDATE identity.customer_devices SET last_seen_at = '{at:O}' WHERE customer_id = '{person.Id}'");

    private async Task<DisqualificationReason?[]> ReasonsAsync(Guid group) => [.. (await factory.Services.PriceGroupAsync(group)).Evaluation.Members.Select(m => m.Reason)];

    /// <summary>Examples 1 and 2 are one group: C adds the missing 2,000. D is on A's phone, and A's dairy is on promotion.</summary>
    [Fact]
    public async Task Examples1And2_TheDocumentedGroup()
    {
        var admin = await factory.SuperAdminClientAsync();
        var dairy = await admin.CreateCategoryIdAsync();
        var (_, milk) = await admin.PublishProductAsync(dairy, price: 20_000);
        var (ofA, ofB, ofC, missing, ofD) = (await ProductAsync(10_000), await ProductAsync(15_000), await ProductAsync(8_000), await ProductAsync(2_000), await ProductAsync(12_000));
        await admin.LivePromotionAsync(PricingTestHelpers.PromotionBody(scope: "Category", targetIds: [dairy]));
        var people = await factory.PeopleAsync(3);
        var campaign = await CampaignAsync();
        var group = await GroupAsync(
            campaign, (people[0], [(milk, 1), (ofA, 1)]), (people[1], [(ofB, 1)]), (people[2], [(ofC, 1)]), (await OnTheDeviceOfAsync(people[0]), [(ofD, 1)]));

        var first = await factory.Services.PriceGroupAsync(group.Id);

        (first.Evaluation.QualifyingMembers, first.Evaluation.Tier!.Value, first.OrganiserReward, first.Priced.Quote.Total).ShouldBe((1, 500, 3_150, 59_850));
        first.Evaluation.Members.Select(m => (m.Reason, m.Missing)).ShouldBe(
            [(null, 0), (DisqualificationReason.ParticipationNotMet, 2_000), (DisqualificationReason.DeviceSharedWithOrganiser, 0)]);
        first.Priced.Quote.Discounts.Select(d => (d.Source, d.Amount)).ShouldBe([(DiscountSource.Promotion, 2_000), (DiscountSource.GroupReward, 3_150)], ignoreOrder: true);
        first.Priced.Quote.Discounts.Single(d => d.Source == DiscountSource.GroupReward).SourceId.ShouldBe(campaign);

        (await factory.SetGroupItemAsync(people[2], group, missing, 1)).Code().ShouldBe("ok");
        var second = await factory.Services.PriceGroupAsync(group.Id);

        (second.Evaluation.QualifyingMembers, second.Evaluation.Tier!.Value, second.OrganiserReward, second.Priced.Quote.Total).ShouldBe((2, 800, 5_200, 59_800));
    }

    /// <summary>Example 3: A's first product is no longer sold, and both have the other one.</summary>
    [Theory]
    [InlineData("Percent", 500, "GroupSubtotal", 500, 167, 333)] // 3a
    [InlineData("Percent", 500, "OrganiserItemsSubtotal", 167, 167, 0)]
    [InlineData("Fixed", 1_000, "GroupSubtotal", 1_000, 333, 667)] // 3b
    [InlineData("Fixed", 1_000, "OrganiserItemsSubtotal", 1_000, 1_000, 0)]
    public async Task Example3_TwoPeopleWithOneProduct(string type, long value, string basis, long reward, long ofA, long ofB)
    {
        var (gone, shared) = (await ProductAsync(5_000), await ProductAsync(3_333));
        var people = await factory.PeopleAsync(2);
        var group = await GroupAsync(await CampaignAsync(Example3Body(type, value, basis)), (people[0], [(gone, 1), (shared, 1)]), (people[1], [(shared, 2)]));
        await factory.ExecuteAsync($"UPDATE catalog.product_variants SET is_active = false WHERE id = '{gone}'");

        var pricing = await factory.Services.PriceGroupAsync(group.Id);

        pricing.Lines.Select(l => (l.Position, l.CustomerId, l.Input.VariantId, l.Input.Issue is not null))
            .ShouldBe([(0, people[0].Id, gone, true), (1, people[0].Id, shared, false), (2, people[1].Id, shared, false)]);
        (pricing.Priced.Quote.Subtotal, pricing.OrganiserReward).ShouldBe((9_999, reward));
        Enumerable.Range(0, 3).Select(p => pricing.Priced.LineDiscounts.GetValueOrDefault(p)).ShouldBe([0, ofA, ofB]);
    }

    [Theory]
    [InlineData("Percent", 500)]
    [InlineData("Fixed", 1_000)]
    public async Task Example3c_NothingOfTheOrganiserCanBeOrdered(string type, long value)
    {
        var (gone, other) = (await ProductAsync(5_000), await ProductAsync(3_333));
        var people = await factory.PeopleAsync(2);
        var group = await GroupAsync(await CampaignAsync(Example3Body(type, value, "OrganiserItemsSubtotal")), (people[0], [(gone, 1)]), (people[1], [(other, 2)]));
        await factory.ExecuteAsync($"UPDATE catalog.product_variants SET is_active = false WHERE id = '{gone}'");

        var pricing = await factory.Services.PriceGroupAsync(group.Id);

        (pricing.Evaluation.Tier!.Value, pricing.OrganiserReward, pricing.Priced.Quote.Discounts.Count).ShouldBe((value, 0, 0));
    }

    private static JsonObject Example3Body(string type, long value, string basis) => CampaignTestHelpers.Body()
        .With("rules.participation.minMemberSubtotal", 5_000)
        .With("rules.organiserReward.valueType", type)
        .With("rules.organiserReward.basis", basis)
        .With("rules.organiserReward.tiers", new JsonArray(new JsonObject { ["qualifyingMembers"] = 1, ["value"] = value }));

    /// <summary>Example 4 (D-074, D-033).</summary>
    [Fact]
    public async Task Example4_AFriendDeletesTheAccount_AndComesBack()
    {
        var people = await factory.PeopleAsync(3);
        var group = await GroupAsync(
            await CampaignAsync(), (people[0], [(await ProductAsync(30_000), 1)]), (people[1], [(await ProductAsync(15_000), 1)]), (people[2], [(await ProductAsync(20_000), 1)]));
        async Task<(long, long, long)> PriceAsync()
        {
            var pricing = await factory.Services.PriceGroupAsync(group.Id);
            return (pricing.Evaluation.Tier!.Value, pricing.OrganiserReward, pricing.Priced.Quote.Subtotal);
        }

        (await PriceAsync()).ShouldBe((800, 5_200, 65_000));

        (await factory.Client(people[1].Session.AccessToken).DeleteAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await PriceAsync()).ShouldBe((500, 3_250, 65_000));
        (await ReasonsAsync(group.Id)).ShouldBe([DisqualificationReason.AccountInactive, null]);

        using var travel = factory.Clock.Travel(TimeSpan.FromSeconds(61)); // the next code of the same number
        await factory.SignInCustomerAsync(people[1].Session.Phone, people[1].Session.DeviceId);
        (await PriceAsync()).ShouldBe((800, 5_200, 65_000));
    }

    /// <summary>Example 5 (D-068, D-073).</summary>
    [Fact]
    public async Task Example5_TheThirdRewardedGroupIsTheLast()
    {
        var (campaign, otherCampaign) = (await CampaignAsync(), await CampaignAsync());
        var people = await factory.PeopleAsync(2);
        var group = await GroupAsync(campaign, (people[0], [(await ProductAsync(30_000), 1)]), (people[1], [(await ProductAsync(10_000), 1)]));
        var yesterday = DateTimeOffset.UtcNow.AddDays(-1);
        Task EarlierAsync(Guid inCampaign, params string[] rewards) =>
            factory.SeedGroupAsync(inCampaign, people[0].Id, yesterday, [new(Guid.CreateVersion7(), "Qualified")], rewards);
        await EarlierAsync(campaign, "Applied");
        await EarlierAsync(campaign, "Granted");
        await EarlierAsync(campaign, "Void", "Void");
        await EarlierAsync(otherCampaign, "Applied");

        var third = await factory.Services.PriceGroupAsync(group.Id);
        (third.Evaluation.NoReward, third.OrganiserReward, third.Priced.Quote.Subtotal).ShouldBe((null, 2_000, 40_000));

        await EarlierAsync(campaign, "Pending");
        var fourth = await factory.Services.PriceGroupAsync(group.Id);
        (fourth.Evaluation.NoReward, fourth.OrganiserReward, fourth.Priced.Quote.DiscountTotal).ShouldBe((NoRewardReason.OrganiserLimitReached, 0, 0));
        fourth.Evaluation.QualifyingMembers.ShouldBe(1);
    }

    /// <summary>Example 6: the maximum is for the total of the group.</summary>
    [Fact]
    public async Task Example6_TogetherMoreThanTheMaximum()
    {
        var variant = await ProductAsync(5_000);
        await factory.ExecuteAsync($"UPDATE catalog.product_variants SET max_per_order = 6 WHERE id = '{variant}'");
        var people = await factory.PeopleAsync(2);
        var group = await GroupAsync(await CampaignAsync(), (people[0], [(variant, 3)]), (people[1], [(variant, 3)]));
        (await factory.Services.PriceGroupAsync(group.Id)).Priced.Quote.Subtotal.ShouldBe(30_000);

        await factory.ExecuteAsync($"UPDATE catalog.product_variants SET max_per_order = 5 WHERE id = '{variant}'");
        var pricing = await factory.Services.PriceGroupAsync(group.Id);

        const string Text = "إجمالي الكمية في الطلب الجماعي أكبر من الحد المسموح لهذا المنتج (5)";
        pricing.Priced.Quote.Lines.Select(l => (l.Issue!.Code, l.Issue.Message)).ShouldBe([("cart.max_per_order_exceeded", Text), ("cart.max_per_order_exceeded", Text)]);
        (pricing.Priced.Quote.Subtotal, pricing.Priced.Quote.CanCheckout, pricing.OrganiserReward).ShouldBe((0, false, 0));
        pricing.Evaluation.Members.Single().Missing.ShouldBe(10_000);
    }

    /// <summary>D-076: nearly sold out and over the maximum at once. There is enough in stock, so the text names the maximum.</summary>
    [Fact]
    public async Task OverTheMaximum_WithLowStock_NamesTheMaximum()
    {
        var variant = await ProductAsync(5_000, stock: 4);
        var people = await factory.PeopleAsync(2);
        var group = await GroupAsync(await CampaignAsync(), (people[0], [(variant, 2)]), (people[1], [(variant, 2)]));
        await factory.ExecuteAsync($"UPDATE catalog.product_variants SET max_per_order = 3 WHERE id = '{variant}'");

        var lines = (await factory.Services.PriceGroupAsync(group.Id)).Priced.Quote.Lines;

        const string Text = "إجمالي الكمية في الطلب الجماعي أكبر من الحد المسموح لهذا المنتج (3)";
        lines.Select(l => (l.Availability, l.Issue!.Message)).ShouldBe([(LineAvailability.LowStock, Text), (LineAvailability.LowStock, Text)]);
    }

    /// <summary>AC 6.</summary>
    [Theory]
    [InlineData(CustomerStatus.Blocked)]
    [InlineData(CustomerStatus.PendingDeletion)]
    [InlineData(CustomerStatus.Deleted)]
    public async Task OnlyAnActiveAccountCounts(CustomerStatus status)
    {
        var people = await factory.PeopleAsync(2);
        var group = await GroupAsync(await CampaignAsync(), (people[0], [(await ProductAsync(30_000), 1)]), (people[1], [(await ProductAsync(10_000), 1)]));

        await factory.SetCustomerStatusAsync(people[1].Id, status);
        var withoutFriend = await factory.Services.PriceGroupAsync(group.Id);
        (withoutFriend.Evaluation.Members.Single().Reason, withoutFriend.Evaluation.NoReward, withoutFriend.OrganiserReward, withoutFriend.Priced.Quote.Subtotal)
            .ShouldBe((DisqualificationReason.AccountInactive, null, 0, 40_000));

        await factory.SetCustomerStatusAsync(people[1].Id, CustomerStatus.Active);
        await factory.SetCustomerStatusAsync(people[0].Id, status);
        var withoutOrganiser = await factory.Services.PriceGroupAsync(group.Id);
        (withoutOrganiser.Evaluation.Members.Single().Reason, withoutOrganiser.Evaluation.NoReward, withoutOrganiser.OrganiserReward, withoutOrganiser.Priced.Quote.Subtotal)
            .ShouldBe((null, NoRewardReason.OrganiserInactive, 0, 40_000));
    }

    /// <summary>AC 12, and a person without a customer row does not count.</summary>
    [Fact]
    public async Task UnknownProductsAndPeople_ChangeNothingForTheOthers()
    {
        var (shared, own) = (await ProductAsync(10_000), await ProductAsync(4_000));
        var (a, b) = (await factory.PersonAsync(), await factory.PersonAsync());
        var stranger = Guid.CreateVersion7();
        var group = await factory.SeedGroupAsync(await CampaignAsync(), a.Id, null, [new(b.Id), new(stranger, JoinedAt: DateTimeOffset.UtcNow)]);
        await factory.SeedItemsAsync(group, a.Id, (Guid.CreateVersion7(), 1), (own, 1), (shared, 1));
        await factory.SeedItemsAsync(group, b.Id, (shared, 1));
        await factory.SeedItemsAsync(group, stranger, (shared, 2), (own, 1));

        var pricing = await factory.Services.PriceGroupAsync(group);

        pricing.Lines.Select(l => (l.Position, l.CustomerId, l.Input.VariantId, l.Input.Quantity))
            .ShouldBe([(0, a.Id, own, 1), (1, a.Id, shared, 1), (2, b.Id, shared, 1), (3, stranger, shared, 2), (4, stranger, own, 1)]);
        pricing.Evaluation.Members.Select(m => (m.Reason, m.ItemsSubtotal)).ShouldBe([(null, 10_000), (DisqualificationReason.AccountInactive, 24_000)]);
        pricing.Priced.Quote.Subtotal.ShouldBe(48_000);
    }

    /// <summary>AC 7 with a stopped clock: exactly 30 days old is over, one microsecond younger is not.</summary>
    [Fact]
    public async Task TheAccountsOfADevice_AreThoseOfTheLast30Days()
    {
        var product = await ProductAsync(10_000);
        var (a, b) = (await factory.PersonAsync(), await factory.PersonAsync());
        var group = await GroupAsync(await CampaignAsync(), (a, [(product, 1)]), (b, [(product, 1)]));
        var others = new[] { await OnTheDeviceOfAsync(b), await OnTheDeviceOfAsync(b), await OnTheDeviceOfAsync(b) };
        var now = new DateTimeOffset(DateTimeOffset.UtcNow.AddMinutes(1).Ticks / 10 * 10, TimeSpan.Zero);
        using var _ = factory.Clock.Freeze(now);

        (await ReasonsAsync(group.Id)).ShouldBe([DisqualificationReason.TooManyAccountsOnDevice]);

        await SeenAsync(others[2], now.AddDays(-30));
        (await ReasonsAsync(group.Id)).ShouldBe([null]);
        await SeenAsync(others[2], now.AddDays(-30).AddMicroseconds(1));
        (await ReasonsAsync(group.Id)).ShouldBe([DisqualificationReason.TooManyAccountsOnDevice]);

        // B's own row is old, because B only opened the app since; B is still one of the four, and of the three.
        await SeenAsync(b, now.AddDays(-45));
        (await ReasonsAsync(group.Id)).ShouldBe([DisqualificationReason.TooManyAccountsOnDevice]);
        await SeenAsync(others[2], now.AddDays(-45));
        (await ReasonsAsync(group.Id)).ShouldBe([null]);
    }

    /// <summary>08 §4.3 counts accounts, not active accounts: a phone does not get better when some of them are blocked.</summary>
    [Theory]
    [InlineData(CustomerStatus.Blocked)]
    [InlineData(CustomerStatus.PendingDeletion)]
    public async Task TheAccountsOfADevice_CountInAnyStatus(CustomerStatus status)
    {
        var product = await ProductAsync(10_000);
        var (a, b) = (await factory.PersonAsync(), await factory.PersonAsync());
        var group = await GroupAsync(await CampaignAsync(), (a, [(product, 1)]), (b, [(product, 1)]));
        for (var i = 0; i < 3; i++)
        {
            await factory.SetCustomerStatusAsync((await OnTheDeviceOfAsync(b)).Id, status);
        }

        (await ReasonsAsync(group.Id)).ShouldBe([DisqualificationReason.TooManyAccountsOnDevice]);
    }

    [Fact]
    public async Task UnknownDevices_AreNoSignal()
    {
        var product = await ProductAsync(10_000);
        var people = await factory.PeopleAsync(3);
        var group = await GroupAsync(await CampaignAsync(), (people[0], [(product, 1)]), (people[1], [(product, 1)]), (people[2], [(product, 1)]));
        await factory.ExecuteAsync($"UPDATE gamification.group_order_members SET join_device_hash = NULL WHERE group_order_id = '{group.Id}'");

        var evaluation = (await factory.Services.PriceGroupAsync(group.Id)).Evaluation;

        (evaluation.QualifyingMembers, evaluation.Signals.Count).ShouldBe((2, 0));
    }

    /// <summary>AC 8 (D-071): the sixth web join alone marks the group, and the reward stays.</summary>
    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public async Task ManyWebJoins_OnlyMarkTheGroup(int joins, bool flag)
    {
        var product = await ProductAsync(10_000);
        var people = await factory.PeopleAsync(2);
        var joined = DateTimeOffset.UtcNow.AddMinutes(-1);
        var group = await factory.SeedGroupAsync(
            await CampaignAsync(),
            people[0].Id,
            null,
            [
                new(people[1].Id, Via: "Web", Ip: "198.51.100.7", JoinedAt: joined, Device: "aa"),
                new(Guid.CreateVersion7(), JoinedAt: joined.AddSeconds(1), Device: "aa"),
                .. Enumerable.Range(1, joins - 1).Select(i => new SeedMember(Guid.CreateVersion7(), Status: "Left", Via: "Web", Ip: "198.51.100.7", JoinedAt: joined.AddMinutes(-i))),
            ]);
        await factory.SeedItemsAsync(group, people[0].Id, (product, 1));
        await factory.SeedItemsAsync(group, people[1].Id, (product, 1));

        var pricing = await factory.Services.PriceGroupAsync(group);

        pricing.Evaluation.Signals.Select(s => s.Type).Contains(FraudSignalType.ManyWebJoinsFromOneIp).ShouldBe(flag);
        (pricing.Evaluation.ShouldFlag, pricing.OrganiserReward).ShouldBe((flag, 1_000));
    }

    /// <summary>AC 5 and the delivered order, as the evaluator gets them.</summary>
    [Fact]
    public async Task NewCustomersOnly_NeverOrderedNorCountedBefore()
    {
        var admin = await factory.SuperAdminClientAsync();
        var product = await ProductAsync(10_000);
        var (a, counted, unknown) = (await factory.PersonAsync(), await factory.PersonAsync(), await factory.PersonAsync());
        var buyer = await factory.NewBuyerAsync();
        var campaign = await CampaignAsync(CampaignTestHelpers.Body().With("rules.eligibility.invitees", "NewCustomersOnly"));
        var group = await GroupAsync(campaign, (a, [(product, 1)]), (new(buyer.Session), [(product, 1)]), (counted, [(product, 1)]), (unknown, [(product, 1)]));
        (await ReasonsAsync(group.Id)).ShouldBe([null, null, null]);

        await admin.AdvanceAsync(await buyer.CheckoutIdAsync(product), "Confirmed", "Preparing", "OutForDelivery", "Delivered");
        await factory.SeedGroupAsync(await CampaignAsync(), Guid.CreateVersion7(), DateTimeOffset.UtcNow.AddDays(-90), [new(counted.Id, "Qualified")], "Void");

        (await ReasonsAsync(group.Id)).ShouldBe([DisqualificationReason.HasDeliveredOrder, DisqualificationReason.CountedBefore, null]);
    }

    /// <summary>The copied cart: a product that is sold out is not asked for, and without any product nobody can fulfil the task.</summary>
    [Fact]
    public async Task TheTemplate_IsComparedWithTheStockOfNow()
    {
        var (rice, oil) = (await ProductAsync(3_000), await ProductAsync(4_000));
        var people = await factory.PeopleAsync(2);
        var campaign = await CampaignAsync(CampaignTestHelpers.Body().With("rules.participation.rule", "CopyOrganiserCart"));
        var group = await GroupAsync(campaign, (people[0], [(rice, 2), (oil, 1)]), (people[1], [(rice, 2)]));
        async Task<(DisqualificationReason?, long)> FriendAsync()
        {
            var friend = (await factory.Services.PriceGroupAsync(group.Id)).Evaluation.Members.Single();
            return (friend.Reason, friend.Missing);
        }

        (await FriendAsync()).ShouldBe((DisqualificationReason.ParticipationNotMet, 1));

        await factory.ExecuteAsync($"UPDATE catalog.product_variants SET stock_qty = 0 WHERE id = '{oil}'");
        (await FriendAsync()).ShouldBe((null, 0));
        await factory.ExecuteAsync($"UPDATE catalog.product_variants SET is_active = false WHERE id = '{rice}'");
        (await FriendAsync()).ShouldBe((DisqualificationReason.TemplateUnavailable, 0));
    }

    /// <summary>AC 11: what the friend used up or owns does not matter, only the organiser's.</summary>
    [Fact]
    public async Task ThePromoCodeAndTheCredit_AreTheOrganisers()
    {
        var product = await ProductAsync(10_000);
        var code = await (await factory.SuperAdminClientAsync()).LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(discountType: "Fixed", value: 300));
        var (organiser, friend) = (await factory.NewBuyerAsync(), await factory.NewBuyerAsync());
        var group = await GroupAsync(await CampaignAsync(), (new(organiser.Session), [(product, 1)]), (new(friend.Session), [(product, 1)]));
        await factory.GiveCreditAsync(friend.Session.CustomerId, 5_000);
        await friend.CheckoutIdAsync(product, promoCode: code);

        var before = (await factory.Services.PriceGroupAsync(group.Id, code, useCredit: true)).Priced;
        (before.Quote.PromoCode!.Status, before.PromoCodeAmount, before.Quote.CreditApplied, before.Quote.CreditAvailable).ShouldBe((QuotePromoCodeStatus.Applied, 300, 0, 0));

        await organiser.CheckoutIdAsync(product, promoCode: code);
        await factory.GiveCreditAsync(organiser.Session.CustomerId, 700);
        var after = (await factory.Services.PriceGroupAsync(group.Id, code, useCredit: true)).Priced;
        (after.Quote.PromoCode!.Status, after.PromoCodeAmount, after.Quote.CreditApplied, after.Quote.CreditAvailable).ShouldBe((QuotePromoCodeStatus.LimitReached, 0, 700, 700));

        var plain = (await factory.Services.PriceGroupAsync(group.Id)).Priced.Quote;
        (plain.PromoCode, plain.CreditApplied).ShouldBe((null, 0));
    }

    /// <summary>
    /// B2a: neither delivery nor used credit is in the basis. 5 % of 40,000 = 2,000; not 1,965 (700 credit taken off) and not 2,125
    /// (2,500 delivery added).
    /// </summary>
    [Fact]
    public async Task ACreditReward_IsNotLess_WhenTheOrganiserPaysWithCredit()
    {
        var people = await factory.PeopleAsync(2);
        var campaign = await CampaignAsync(CampaignTestHelpers.Body().With("rules.organiserReward.kind", "Credit"));
        var group = await GroupAsync(campaign, (people[0], [(await ProductAsync(30_000), 1)]), (people[1], [(await ProductAsync(10_000), 1)]));
        await factory.GiveCreditAsync(people[0].Id, 700);

        var pricing = await factory.Services.PriceGroupAsync(group.Id, useCredit: true);

        (pricing.Priced.Quote.CreditApplied, pricing.Priced.Quote.DeliveryFee, pricing.OrganiserReward).ShouldBe((700, 2_500, 2_000));
    }

    /// <summary>The reward is the group discount alone: 5 % of 40,000 − 300 = 1,985, not 2,285. The code also works while no friend counts.</summary>
    [Fact]
    public async Task ThePromoCode_IsNotPartOfTheReward_AndNeedsNoTier()
    {
        var code = await (await factory.SuperAdminClientAsync()).LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(discountType: "Fixed", value: 300));
        var people = await factory.PeopleAsync(2);
        var group = await GroupAsync(await CampaignAsync(), (people[0], [(await ProductAsync(30_000), 1)]), (people[1], []));

        var alone = await factory.Services.PriceGroupAsync(group.Id, code);
        (alone.Evaluation.Tier, alone.Priced.PromoCodeAmount, alone.OrganiserReward).ShouldBe((null, 300, 0));

        (await factory.SetGroupItemAsync(people[1], group, await ProductAsync(10_000), 1)).Code().ShouldBe("ok");
        var together = await factory.Services.PriceGroupAsync(group.Id, code);
        (together.Priced.PromoCodeAmount, together.OrganiserReward, together.Priced.Quote.DiscountTotal).ShouldBe((300, 1_985, 2_285));
    }

    /// <summary>A has one product for 30,000 and B one for 10,000, unless B adds nothing: B counts, and 5 % of the group are 2,000.</summary>
    private async Task<(Guid Group, GroupPerson A, GroupPerson B)> PairAsync(JsonObject? body = null, bool friendAdds = true)
    {
        var (a, b) = (await factory.PersonAsync(), await factory.PersonAsync());
        var group = await factory.SeedGroupAsync(await CampaignAsync(body), a.Id, null, [new(b.Id)]);
        await factory.SeedItemsAsync(group, a.Id, (await ProductAsync(30_000), 1));
        if (friendAdds)
        {
            await factory.SeedItemsAsync(group, b.Id, (await ProductAsync(10_000), 1));
        }

        return (group, a, b);
    }

    /// <summary>
    /// B3b verdict 1: the promotion takes 10,000, and the cap of 30 % (12,000) leaves 2,000 of a reward that would be 6,000 (20 % of
    /// 30,000) or 4,500 (20 % of A's 22,500). What the organiser gets is what is on the order.
    /// </summary>
    [Theory]
    [InlineData("GroupSubtotal")]
    [InlineData("OrganiserItemsSubtotal")]
    public async Task ARewardCutByTheCap_IsWhatIsLeftOfIt(string basis)
    {
        await (await factory.SuperAdminClientAsync()).LivePromotionAsync(PricingTestHelpers.PromotionBody(value: 2_500));
        var (group, _, _) = await PairAsync(CampaignTestHelpers.Body()
            .With("rules.organiserReward.basis", basis)
            .With("rules.organiserReward.tiers.0.value", 2_000)
            .With("rules.organiserReward.tiers.1.value", 2_100)
            .With("rules.organiserReward.tiers.2.value", 2_200));

        var pricing = await factory.Services.PriceGroupAsync(group);

        (pricing.OrganiserReward, pricing.Priced.Quote.DiscountTotal, pricing.Priced.LineDiscounts.Values.Sum(), pricing.Priced.Quote.Total)
            .ShouldBe((2_000, 12_000, 12_000, 30_500));
    }

    /// <summary>B3b verdict 2: a reward that cannot be combined loses neither the code while there is no reward, nor ever the credit.</summary>
    [Fact]
    public async Task ANonStackableReward_KeepsTheCodeUntilItIsReached_AndAlwaysTheCredit()
    {
        var code = await (await factory.SuperAdminClientAsync()).LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(discountType: "Fixed", value: 300));
        var (group, a, b) = await PairAsync(CampaignTestHelpers.Body().With("rules.stackable", false), friendAdds: false);
        await factory.GiveCreditAsync(a.Id, 700);
        async Task<(QuotePromoCodeStatus?, long, long, long)> PriceAsync()
        {
            var pricing = await factory.Services.PriceGroupAsync(group, code, useCredit: true);
            return (pricing.Priced.Quote.PromoCode?.Status, pricing.Priced.PromoCodeAmount, pricing.Priced.Quote.CreditApplied, pricing.OrganiserReward);
        }

        (await PriceAsync()).ShouldBe((QuotePromoCodeStatus.Applied, 300, 700, 0));

        await factory.SeedItemsAsync(group, b.Id, (await ProductAsync(10_000), 1));
        (await PriceAsync()).ShouldBe((QuotePromoCodeStatus.NotCombinable, 0, 700, 2_000));
    }

    /// <summary>B3b verdict 3 (08 §5): 5 % of 40,000 − 300 = 1,985. A's share of the code is 225, and 5 % of 29,775 are 1,488.75.</summary>
    [Theory]
    [InlineData("GroupSubtotal", 1_985)]
    [InlineData("OrganiserItemsSubtotal", 1_489)]
    public async Task ACreditReward_IsCalculatedAfterThePromoCode(string basis, long reward)
    {
        var code = await (await factory.SuperAdminClientAsync()).LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(discountType: "Fixed", value: 300));
        var (group, _, _) = await PairAsync(CampaignTestHelpers.Body().With("rules.organiserReward.kind", "Credit").With("rules.organiserReward.basis", basis));

        var pricing = await factory.Services.PriceGroupAsync(group, code);

        (pricing.Priced.PromoCodeAmount, pricing.Priced.Quote.DiscountTotal, pricing.OrganiserReward).ShouldBe((300, 300, reward));
    }

    /// <summary>B3b verdict 4: too few friends to order is a matter of the checkout; the price already shows the reached tier.</summary>
    [Fact]
    public async Task TooFewFriendsToCheckOut_DoNotTakeTheRewardAway()
    {
        var (group, _, _) = await PairAsync(CampaignTestHelpers.Body().With("rules.group.minQualifyingMembersToCheckout", 2));

        var pricing = await factory.Services.PriceGroupAsync(group);

        (pricing.Evaluation.HasEnoughMembers, pricing.Evaluation.Tier!.Value, pricing.OrganiserReward, pricing.Priced.Quote.DiscountTotal).ShouldBe((false, 500, 2_000, 2_000));
    }

    /// <summary>B3b verdict 5 (08 §4.1): any earlier group, also one of the same organiser, whatever happened to its reward.</summary>
    [Fact]
    public async Task CountedBefore_WithTheSameOrganiser_CountsToo()
    {
        var (group, a, b) = await PairAsync(CampaignTestHelpers.Body().With("rules.eligibility.invitees", "NewCustomersOnly"));
        (await ReasonsAsync(group)).ShouldBe([null]);

        await factory.SeedGroupAsync(await CampaignAsync(), a.Id, DateTimeOffset.UtcNow.AddDays(-3), [new(b.Id, "Qualified")], "Void");

        (await ReasonsAsync(group)).ShouldBe([DisqualificationReason.CountedBefore]);
    }

    /// <summary>B3b verdict 7 (08 §4.3): every account on the friend's phone counts, the organiser's too. B and two others are three, A is the fourth.</summary>
    [Fact]
    public async Task TheOrganisersAccountOnTheFriendsPhone_CountsToo()
    {
        var product = await ProductAsync(10_000);
        var (a, b) = (await factory.PersonAsync(), await factory.PersonAsync());
        var group = await GroupAsync(await CampaignAsync(), (a, [(product, 1)]), (b, [(product, 1)]));
        await OnTheDeviceOfAsync(b);
        await OnTheDeviceOfAsync(b);
        (await ReasonsAsync(group.Id)).ShouldBe([null]);

        using var travel = factory.Clock.Travel(TimeSpan.FromSeconds(61)); // the next code of the same number
        await factory.SignInCustomerAsync(a.Session.Phone, b.Session.DeviceId);

        (await ReasonsAsync(group.Id)).ShouldBe([DisqualificationReason.TooManyAccountsOnDevice]);
    }

    /// <summary>B3b verdict 8: with the limits of <c>appsettings.json</c> one friend on the organiser's phone does not mark the group, two do.</summary>
    [Fact]
    public async Task TwoSignals_MarkTheGroup_WithTheSettingsOfTheApp()
    {
        var product = await ProductAsync(10_000);
        var people = await factory.PeopleAsync(3);
        var joined = DateTimeOffset.UtcNow.AddMinutes(-1);
        var group = await factory.SeedGroupAsync(
            await CampaignAsync(), people[0].Id, null, [new(people[1].Id, Device: "aa", JoinedAt: joined), new(people[2].Id, JoinedAt: joined.AddSeconds(1))]);
        await factory.SeedItemsAsync(group, people[0].Id, (product, 1));
        await factory.ExecuteAsync($"UPDATE gamification.group_order_members SET join_device_hash = 'aa' WHERE group_order_id = '{group}' AND role = 'Organiser'");
        async Task<(int, bool)> SignalsAsync()
        {
            var evaluation = (await factory.Services.PriceGroupAsync(group)).Evaluation;
            return (evaluation.Signals.Count, evaluation.ShouldFlag);
        }

        (await SignalsAsync()).ShouldBe((1, false));

        await factory.ExecuteAsync($"UPDATE gamification.group_order_members SET join_device_hash = 'aa' WHERE group_order_id = '{group}'");
        (await SignalsAsync()).ShouldBe((2, true));
    }

    /// <summary>
    /// AC 9. The template is one more call of the catalog, which reads the variants and the category tree: two statements, whatever its size.
    /// </summary>
    [Fact]
    public async Task TheNumberOfQueries_DoesNotDependOnTheGroup()
    {
        var admin = await factory.SuperAdminClientAsync();
        var productId = await admin.CreateProductAsync(await admin.CreateCategoryIdAsync());
        var variants = new List<Guid>();
        for (var i = 0; i < 40; i++)
        {
            variants.Add(await admin.CreateVariantAsync(productId, stock: 1_000));
        }

        await admin.ActivateProductAsync(productId);
        var counter = new CommandCounter();
        await using var host = factory.HostWith(s => s.ConfigureDbContext<ZebdaDbContext>(o => o.AddInterceptors(counter)));
        async Task<Guid> SeedAsync(int members, int lines, Guid campaign)
        {
            var friends = Enumerable.Range(0, members)
                .Select(i => new SeedMember(Guid.CreateVersion7(), Via: "Web", Ip: "192.0.2.9", Device: Convert.ToHexStringLower(Guid.NewGuid().ToByteArray()))).ToList();
            var group = await factory.SeedGroupAsync(campaign, Guid.CreateVersion7(), null, friends);
            foreach (var friend in friends)
            {
                await factory.SeedItemsAsync(group, friend.Customer, [.. variants.Take(lines).Select(v => (v, 1))]);
            }

            return group;
        }

        async Task<int> CountAsync(Guid group)
        {
            counter.Statements.Clear();
            var pricing = await host.Services.PriceGroupAsync(group);
            pricing.Priced.Quote.Lines.Count.ShouldBeGreaterThan(0);
            return counter.Statements.Count;
        }

        var campaign = await CampaignAsync();
        var small = await SeedAsync(1, 1, campaign);
        await CountAsync(small); // fills the settings cache

        var smallest = await CountAsync(small);
        smallest.ShouldBeGreaterThan(5);
        (await CountAsync(await SeedAsync(10, 1, campaign))).ShouldBe(smallest);
        (await CountAsync(await SeedAsync(1, 40, campaign))).ShouldBe(smallest);
        (await CountAsync(await SeedAsync(10, 4, campaign))).ShouldBe(smallest);

        var copying = await CampaignAsync(CampaignTestHelpers.Body().With("rules.participation.rule", "CopyOrganiserCart"));
        foreach (var size in new[] { 1, 40 })
        {
            var group = await SeedAsync(1, 1, copying);
            var template = string.Join(',', variants.Take(size).Select(v => $"{{\"variantId\": \"{v}\", \"quantity\": 1}}"));
            await factory.ExecuteAsync($"UPDATE gamification.group_orders SET template_items = '[{template}]' WHERE id = '{group}'");
            (await CountAsync(group)).ShouldBe(smallest + 2);
        }
    }

    /// <summary>A wrong limit stops the start, instead of a group that is never or always marked.</summary>
    [Theory]
    [InlineData("MaxAccountsPerDevice", "0")]
    [InlineData("MaxWebJoinsPerIp", "1001")]
    [InlineData("SignalsToFlag", "0")]
    public async Task AWrongFraudLimit_StopsTheStart(string key, string value)
    {
        await using var host = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.UseSetting("ConnectionStrings:Zebda", factory.ConnectionString);
            b.UseSetting("Hangfire:ServerEnabled", "false");
            b.UseSetting("Jwt:SigningKeyPem", ZebdaApiFactory.SigningKeyPem);
            b.UseSetting("Identity:Otp:Pepper", ZebdaApiFactory.OtpPepper);
            b.UseSetting("Gamification:Fraud:" + key, value);
        });

        Should.Throw<Exception>(() => host.Server).ToString().ShouldContain(key);
    }
}
