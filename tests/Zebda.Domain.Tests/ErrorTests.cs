using Zebda.Domain.Common;

namespace Zebda.Domain.Tests;

public class ErrorTests
{
    public static TheoryData<Func<Error>, ErrorType> Factories => new()
    {
        { () => Error.Validation("c", "t"), ErrorType.Validation },
        { () => Error.Unauthorized("c", "t"), ErrorType.Unauthorized },
        { () => Error.Forbidden("c", "t"), ErrorType.Forbidden },
        { () => Error.NotFound("c", "t"), ErrorType.NotFound },
        { () => Error.Conflict("c", "t"), ErrorType.Conflict },
        { () => Error.Unprocessable("c", "t"), ErrorType.Unprocessable },
    };

    [Theory]
    [MemberData(nameof(Factories))]
    public void Factory_SetsType(Func<Error> factory, ErrorType expected)
    {
        var error = factory();

        error.Type.ShouldBe(expected);
        error.Code.ShouldBe("c");
        error.Title.ShouldBe("t");
        error.Detail.ShouldBeNull();
    }

    [Fact]
    public void Errors_WithSameValues_AreEqual()
    {
        var a = new Error("cart.item_out_of_stock", "المنتج غير متوفر", ErrorType.Conflict, "Requested 5, available 2");
        var b = Error.Conflict("cart.item_out_of_stock", "المنتج غير متوفر", "Requested 5, available 2");

        a.ShouldBe(b);
    }
}
