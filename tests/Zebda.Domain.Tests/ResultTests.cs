using Zebda.Domain.Common;

namespace Zebda.Domain.Tests;

public class ResultTests
{
    private static readonly Error Conflict = Error.Conflict("test.conflict", "تعارض");

    [Fact]
    public void Success_IsSuccess_AndHasNoError()
    {
        var result = Result.Success();

        result.IsSuccess.ShouldBeTrue();
        result.IsFailure.ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => result.Error);
    }

    [Fact]
    public void Failure_CarriesError()
    {
        var result = Result.Failure(Conflict);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(Conflict);
    }

    [Fact]
    public void Failure_WithNullError_Throws()
    {
        Should.Throw<ArgumentNullException>(() => Result.Failure(null!));
        Should.Throw<ArgumentNullException>(() => Result.Failure<int>(null!));
    }

    [Fact]
    public void ImplicitConversion_FromError_IsFailure()
    {
        Result result = Conflict;

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("test.conflict");
    }

    [Fact]
    public void GenericSuccess_ExposesValue()
    {
        var result = Result.Success(42);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(42);
    }

    [Fact]
    public void GenericFailure_ValueThrows()
    {
        var result = Result.Failure<string>(Conflict);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(Conflict);
        Should.Throw<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void GenericImplicitConversions_Work()
    {
        Result<string> fromValue = "زبدة";
        Result<string> fromError = Conflict;

        fromValue.Value.ShouldBe("زبدة");
        fromError.Error.ShouldBe(Conflict);
    }
}
