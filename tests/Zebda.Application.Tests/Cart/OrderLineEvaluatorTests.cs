using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Zebda.Application.Cart;
using Zebda.Application.Cart.Contracts;
using Zebda.Application.Catalog.Contracts;

namespace Zebda.Application.Tests.Cart;

/// <summary>P5 B3a: several people can have the same product in one order.</summary>
public sealed class OrderLineEvaluatorTests
{
    /// <summary>Each line alone is fine; together they are one more than allowed.</summary>
    [Theory]
    [InlineData(5, null, 3, 2, false)]
    [InlineData(5, null, 3, 3, true)]
    [InlineData(100, 5, 3, 2, false)]
    [InlineData(100, 5, 3, 3, true)]
    public async Task TheLimits_AreForTheTotalOfAVariant(int stock, int? maxPerOrder, int first, int second, bool issue)
    {
        var (rice, oil) = (CartHandlerTests.Snapshot(stock: stock, maxPerOrder: maxPerOrder), CartHandlerTests.Snapshot());

        var lines = await EvaluateAsync([rice, oil], new(rice.VariantId, first), new(oil.VariantId, 1), new(rice.VariantId, second));

        lines.Select(l => (l.Input.VariantId, l.Input.Quantity, l.Input.Issue is not null))
            .ShouldBe([(rice.VariantId, first, issue), (oil.VariantId, 1, false), (rice.VariantId, second, issue)]);
    }

    [Fact]
    public async Task AnUnknownVariant_IsLeftOut_AndTheSourceStillPointsToTheItem()
    {
        var (rice, oil) = (CartHandlerTests.Snapshot(), CartHandlerTests.Snapshot());

        var lines = await EvaluateAsync([rice, oil], new(rice.VariantId, 1), new(Guid.CreateVersion7(), 1), new(oil.VariantId, 1));

        lines.Select(l => (l.Source, l.Input.Position, l.Snapshot)).ShouldBe([(0, 0, rice), (2, 1, oil)]);
    }

    private static Task<IReadOnlyList<EvaluatedOrderLine>> EvaluateAsync(IReadOnlyList<CatalogVariantSnapshot> known, params OrderLineItem[] items)
    {
        var catalog = Substitute.For<ICatalogVariantReader>();
        catalog.GetSnapshotsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(known);
        return new OrderLineEvaluator(catalog, TimeProvider.System, NullLogger<OrderLineEvaluator>.Instance)
            .EvaluateAsync(items, TestContext.Current.CancellationToken);
    }
}
