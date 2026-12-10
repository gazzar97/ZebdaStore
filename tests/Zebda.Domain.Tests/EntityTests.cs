using Zebda.Domain.Common;

namespace Zebda.Domain.Tests;

public class EntityTests
{
    private sealed class Sample : Entity
    {
        public Sample()
        {
        }

        public Sample(Guid id)
            : base(id)
        {
        }
    }

    [Fact]
    public void NewEntity_HasUuidV7Id()
    {
        var entity = new Sample();

        entity.Id.ShouldNotBe(Guid.Empty);
        entity.Id.Version.ShouldBe(7);
    }

    [Fact]
    public void Ids_AreTimeOrdered()
    {
        var first = new Sample();
        Thread.Sleep(2);
        var second = new Sample();

        string.CompareOrdinal(first.Id.ToString(), second.Id.ToString()).ShouldBeLessThan(0);
    }

    [Fact]
    public void ExplicitId_IsKept()
    {
        var id = Guid.CreateVersion7();

        new Sample(id).Id.ShouldBe(id);
    }
}
