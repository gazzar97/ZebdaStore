using FluentValidation;
using Zebda.Application.Catalog.Admin;
using Zebda.Application.Catalog.Browse;
using Zebda.Application.Common.Validation;
using Zebda.Application.Identity.Admin;
using Zebda.Application.Identity.AdminCustomers;
using Zebda.Application.Ordering;
using Zebda.Application.Pricing.Admin;

namespace Zebda.Application.Tests.Common;

/// <summary>P5 B1b, AC 9: <c>q</c> of the seven lists, next to the length rule each one had.</summary>
public class SearchTextValidatorTests
{
    public static TheoryData<string> Lists => ["products", "admin products", "orders", "customers", "admin users", "promotions", "promo codes"];

    [Theory]
    [MemberData(nameof(Lists))]
    public void Q_MustBeStorable_AndMayBeMissingOrBlank(string list)
    {
        Messages(list, "a\0b").ShouldBe([FreeTextRules.InvalidCharacter]);
        Messages(list, "\0" + new string('a', 200)).Length.ShouldBe(2);
        Messages(list, new string('a', 201)).Length.ShouldBe(1);
        foreach (var q in new[] { null, "", "  ", "جبنة رومي", "%_\\" })
        {
            Messages(list, q).ShouldBeEmpty();
        }
    }

    private static string[] Messages(string list, string? q) => list switch
    {
        "products" => Run(new ListProductsQueryValidator(), new(Q: q)),
        "admin products" => Run(new AdminListProductsQueryValidator(), new(Q: q)),
        "orders" => Run(new AdminListOrdersQueryValidator(), new(Q: q)),
        "customers" => Run(new AdminListCustomersQueryValidator(), new(Q: q)),
        "admin users" => Run(new ListAdminUsersQueryValidator(), new(Q: q)),
        "promotions" => Run(new AdminListPromotionsQueryValidator(), new(Q: q)),
        "promo codes" => Run(new AdminListPromoCodesQueryValidator(), new(Q: q)),
        _ => throw new ArgumentOutOfRangeException(nameof(list), list, null),
    };

    private static string[] Run<T>(AbstractValidator<T> validator, T query)
    {
        var errors = ValidationErrorFormatter.ToErrorDictionary(validator.Validate(query).Errors);
        errors.Keys.ShouldBeSubsetOf(["q"]);
        return errors.TryGetValue("q", out var messages) ? messages : [];
    }
}
