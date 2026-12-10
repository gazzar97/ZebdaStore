using Zebda.Application.Identity.Admin;
using Zebda.Application.Identity.Contracts;

namespace Zebda.Application.Tests.Identity;

public class PermissionsTests
{
    [Fact]
    public void Catalogue_HasTheTwentyKeysOfDocs09_InOrder_WithArabicLabels()
    {
        Permissions.AllKeys.ShouldBe(
        [
            "catalog.read", "catalog.write", "catalog.pricing", "catalog.stock", "orders.read", "orders.status", "orders.cancel",
            "customers.read", "customers.pii", "customers.manage", "rewards.adjust", "marketing.read", "marketing.write",
            "marketing.publish", "reports.read", "reports.export", "settings.read", "settings.write", "admins.manage", "audit.read",
        ]);
        Permissions.Catalogue.ShouldAllBe(p => p.Group.Any(c => c >= '؀' && c <= 'ۿ') && p.Description.Any(c => c >= '؀' && c <= 'ۿ'));
        Permissions.Catalogue.Select(p => p.Group).Distinct().ShouldBe(["المنتجات", "الطلبات", "العملاء", "المكافآت", "التسويق", "التقارير", "الإعدادات", "المستخدمون"]);
    }

    [Fact]
    public void SeededRoles_MatchTheDocs09Matrix()
    {
        var roles = Permissions.SeededRoles.ToDictionary(r => r.Name, r => r.Permissions.ToHashSet());

        roles.Keys.ShouldBe(["SuperAdmin", "CatalogManager", "OrdersManager", "MarketingManager"]);
        roles["SuperAdmin"].SetEquals(Permissions.AllKeys).ShouldBeTrue();
        roles["CatalogManager"].ShouldBe(["catalog.read", "catalog.write", "catalog.pricing", "catalog.stock", "reports.read", "settings.read"], ignoreOrder: true);
        roles["OrdersManager"].ShouldBe(
            ["catalog.read", "catalog.stock", "orders.read", "orders.status", "orders.cancel", "customers.read", "customers.pii", "customers.manage", "reports.read", "settings.read"],
            ignoreOrder: true);
        roles["MarketingManager"].ShouldBe(
            ["catalog.read", "orders.read", "customers.read", "rewards.adjust", "marketing.read", "marketing.write", "marketing.publish", "reports.read", "reports.export", "settings.read"],
            ignoreOrder: true);
        Permissions.SeededRoles.ShouldAllBe(r => !string.IsNullOrWhiteSpace(r.Description));
    }

    [Fact]
    public void IsKnown_AndCatalogueOrder()
    {
        Permissions.IsKnown("audit.read").ShouldBeTrue();
        Permissions.IsKnown("Audit.Read").ShouldBeFalse();
        Permissions.IsKnown(null).ShouldBeFalse();
        Permissions.InCatalogueOrder(["audit.read", "zzz", "catalog.read", "audit.read", "aaa"]).ShouldBe(["catalog.read", "audit.read", "aaa", "zzz"]);
    }
}

public class TemporaryPasswordGeneratorTests
{
    [Fact]
    public void Generates16CharactersWithEveryClass_AndNoAmbiguousCharacters()
    {
        var generator = new TemporaryPasswordGenerator();
        var passwords = Enumerable.Range(0, 200).Select(_ => generator.Generate()).ToList();

        passwords.Distinct().Count().ShouldBe(200);
        foreach (var password in passwords)
        {
            password.Length.ShouldBe(16);
            password.ShouldContain(c => TemporaryPasswordGenerator.Upper.Contains(c));
            password.ShouldContain(c => TemporaryPasswordGenerator.Lower.Contains(c));
            password.ShouldContain(c => TemporaryPasswordGenerator.Digits.Contains(c));
            password.ShouldContain(c => TemporaryPasswordGenerator.Symbols.Contains(c));
            password.IndexOfAny(['0', 'O', 'o', '1', 'l', 'I']).ShouldBe(-1);
        }
    }
}
