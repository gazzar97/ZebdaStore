using FluentValidation;
using FluentValidation.Results;
using Zebda.Application.Common.Validation;

namespace Zebda.Application.Tests;

public class ValidationErrorFormatterTests
{
    private sealed record Line(int Quantity);

    private sealed record Request(string Name, IReadOnlyList<Line> Items);

    private sealed class RequestValidator : AbstractValidator<Request>
    {
        public RequestValidator()
        {
            RuleFor(r => r.Name).NotEmpty().WithMessage("الاسم مطلوب");
            RuleForEach(r => r.Items).ChildRules(line =>
                line.RuleFor(l => l.Quantity).GreaterThan(0).WithMessage("الكمية يجب أن تكون أكبر من صفر"));
        }
    }

    [Theory]
    [InlineData("Name", "name")]
    [InlineData("Items[2].Quantity", "items[2].quantity")]
    [InlineData("address.City", "address.city")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void ToCamelCasePath_ConvertsEachSegment(string? input, string expected) =>
        ValidationErrorFormatter.ToCamelCasePath(input).ShouldBe(expected);

    [Fact]
    public void ToErrorDictionary_KeysAreCamelCase_AndMessagesGrouped()
    {
        var result = new RequestValidator().Validate(new Request("", [new Line(1), new Line(0)]));

        var errors = ValidationErrorFormatter.ToErrorDictionary(result.Errors);

        errors.Keys.ShouldBe(["name", "items[1].quantity"], ignoreOrder: true);
        errors["name"].ShouldBe(["الاسم مطلوب"]);
        errors["items[1].quantity"].ShouldBe(["الكمية يجب أن تكون أكبر من صفر"]);
    }

    [Fact]
    public void ToErrorDictionary_DeduplicatesMessagesPerField()
    {
        var failures = new[]
        {
            new ValidationFailure("Name", "مطلوب"),
            new ValidationFailure("Name", "مطلوب"),
            new ValidationFailure("Name", "قصير جداً"),
        };

        ValidationErrorFormatter.ToErrorDictionary(failures)["name"].ShouldBe(["مطلوب", "قصير جداً"]);
    }

    [Fact]
    public void ToErrorDictionary_Null_Throws() =>
        Should.Throw<ArgumentNullException>(() => ValidationErrorFormatter.ToErrorDictionary(null!));
}
