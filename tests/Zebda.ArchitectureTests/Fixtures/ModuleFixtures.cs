// Fixture types used to prove the module rule is not vacuous (see ModuleBoundaryTests).

namespace Zebda.Fixtures.Catalog
{
    public sealed class CatalogInternalService
    {
        public int Count() => 1;
    }
}

namespace Zebda.Application.Catalog.Contracts
{
    public interface ICatalogFixtureContract
    {
        int Count();
    }
}

namespace Zebda.Fixtures.Ordering
{
    public sealed class ViolatingOrderService(Zebda.Fixtures.Catalog.CatalogInternalService catalog)
    {
        public int Run() => catalog.Count();
    }

    public sealed class CompliantOrderService(Zebda.Application.Catalog.Contracts.ICatalogFixtureContract catalog)
    {
        public int Run() => catalog.Count();
    }
}
