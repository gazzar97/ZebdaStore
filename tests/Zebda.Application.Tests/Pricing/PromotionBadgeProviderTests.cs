using NSubstitute;
using Zebda.Application.Pricing;
using Zebda.Application.Pricing.Badges;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Pricing;

namespace Zebda.Application.Tests.Pricing;

public sealed class PromotionBadgeProviderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private readonly IPromotionReader _reader = Substitute.For<IPromotionReader>();

    private static PromotionRule Rule(string name, PromotionScope scope, int priority, params Guid[] targets) =>
        new(Guid.CreateVersion7(), name, scope, targets, DiscountType.Percent, 1000, null, null, priority, true);

    [Fact]
    public async Task NoProducts_DoesNotReadPromotions()
    {
        var badges = await new PromotionBadgeProvider(_reader).GetBadgesAsync([], Now, TestContext.Current.CancellationToken);

        badges.ShouldBeEmpty();
        await _reader.DidNotReceive().GetLiveAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProductAndAncestorCategoryPromotions_AreBadges_ByPriority_AtMostThree()
    {
        var product = Guid.CreateVersion7();
        var other = Guid.CreateVersion7();
        var category = Guid.CreateVersion7();
        var parent = Guid.CreateVersion7();
        _reader.GetLiveAsync(Now, Arg.Any<CancellationToken>()).Returns(
        [
            Rule("سلة", PromotionScope.Cart, 0),
            Rule("رابع", PromotionScope.Product, 9, product),
            Rule("أب", PromotionScope.Category, 2, parent),
            Rule("منتج", PromotionScope.Product, 1, product),
            Rule("قسم", PromotionScope.Category, 3, category),
            Rule("آخر", PromotionScope.Product, 0, other),
        ]);

        var badges = await new PromotionBadgeProvider(_reader).GetBadgesAsync(
            [new ProductBadgeTarget(product, [category, parent]), new ProductBadgeTarget(Guid.CreateVersion7(), [])],
            Now,
            TestContext.Current.CancellationToken);

        badges.Count.ShouldBe(2);
        badges[product].ShouldBe(["منتج", "أب", "قسم"]);
        badges.Values.Last().ShouldBeEmpty();
    }

    [Fact]
    public async Task NullProducts_Throws() =>
        await Should.ThrowAsync<ArgumentNullException>(() => new PromotionBadgeProvider(_reader).GetBadgesAsync(null!, Now, TestContext.Current.CancellationToken));
}
