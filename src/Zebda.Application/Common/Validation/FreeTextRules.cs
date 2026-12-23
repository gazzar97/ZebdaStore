using FluentValidation;

namespace Zebda.Application.Common.Validation;

/// <summary>Rules for text that staff or customers type.</summary>
public static class FreeTextRules
{
    public const string InvalidCharacter = "النص يحتوي على رمز غير مسموح به";

    /// <summary>PostgreSQL cannot store U+0000: without this rule the save fails with a 500.</summary>
    public static IRuleBuilderOptions<T, string> StorableText<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(text => !text.Contains('\0', StringComparison.Ordinal)).WithMessage(InvalidCharacter);
}
