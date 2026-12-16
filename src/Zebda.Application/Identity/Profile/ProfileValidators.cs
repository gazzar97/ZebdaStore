using FluentValidation;
using Zebda.Application.Identity.Auth;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Profile;

public sealed class UpdateMeRequestValidator : AbstractValidator<UpdateMeRequest>
{
    public const int MaxEmailLength = 254;

    public UpdateMeRequestValidator()
    {
        RuleFor(r => r.FullName)
            .Must(name => Customer.NormalizeFullName(name).Length is >= 2 and <= 100)
            .WithMessage("الاسم يجب أن يكون بين 2 و100 حرف");

        RuleFor(r => r.Email)
            .Must(email => Customer.NormalizeEmail(email) is not { } normalized || (normalized.Length <= MaxEmailLength && IsValidEmail(normalized)))
            .WithMessage("البريد الإلكتروني غير صحيح");
    }

    /// <summary>A pragmatic address check: one <c>@</c>, non-empty local part, a dotted domain, no whitespace.</summary>
    public static bool IsValidEmail(string email)
    {
        var at = email.IndexOf('@', StringComparison.Ordinal);
        if (at <= 0 || at != email.LastIndexOf('@') || email.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var domain = email[(at + 1)..];
        var dot = domain.LastIndexOf('.');
        return dot > 0 && dot < domain.Length - 1 && !domain.StartsWith('.') && !domain.Contains("..", StringComparison.Ordinal);
    }
}

public sealed class AddressRequestValidator : AbstractValidator<AddressRequest>
{
    public AddressRequestValidator()
    {
        Required(r => r.Label, 50, "اسم العنوان");
        Required(r => r.Governorate, 50, "المحافظة");
        Required(r => r.CityArea, 100, "المنطقة");
        Required(r => r.Street, 200, "الشارع");
        Optional(r => r.Building, 20, "رقم العمارة");
        Optional(r => r.Floor, 20, "الدور");
        Optional(r => r.Apartment, 20, "الشقة");
        Optional(r => r.Landmark, 200, "العلامة المميزة");

        RuleFor(r => r.Latitude)
            .InclusiveBetween(-90m, 90m).WithMessage("خط العرض غير صحيح")
            .Must(HasAtMostSixDecimals).WithMessage("خط العرض يقبل 6 أرقام عشرية كحد أقصى")
            .NotNull().When(r => r.Longitude is not null).WithMessage("يجب إرسال خط العرض وخط الطول معاً");
        RuleFor(r => r.Longitude)
            .InclusiveBetween(-180m, 180m).WithMessage("خط الطول غير صحيح")
            .Must(HasAtMostSixDecimals).WithMessage("خط الطول يقبل 6 أرقام عشرية كحد أقصى")
            .NotNull().When(r => r.Latitude is not null).WithMessage("يجب إرسال خط العرض وخط الطول معاً");
    }

    private static bool HasAtMostSixDecimals(decimal? value) => value is null || decimal.Round(value.Value, 6) == value.Value;

    private void Required(System.Linq.Expressions.Expression<Func<AddressRequest, string>> field, int maxLength, string name) =>
        RuleFor(field)
            .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage($"{name} مطلوب")
            .Must(value => value is null || value.Trim().Length <= maxLength).WithMessage($"{name} يجب ألا يزيد عن {maxLength} حرفاً");

    private void Optional(System.Linq.Expressions.Expression<Func<AddressRequest, string?>> field, int maxLength, string name) =>
        RuleFor(field)
            .Must(value => value is null || value.Trim().Length <= maxLength).WithMessage($"{name} يجب ألا يزيد عن {maxLength} حرفاً");
}

public sealed class SetMyPasswordRequestValidator : AbstractValidator<SetMyPasswordRequest>
{
    public SetMyPasswordRequestValidator()
    {
        RuleFor(r => r.NewPassword)
            .Must(password => password is { Length: >= CustomerPassword.MinLength and <= CustomerPassword.MaxLength })
            .WithMessage("كلمة المرور يجب أن تكون من 8 إلى 128 حرفاً");
        RuleFor(r => r.CurrentPassword)
            .MaximumLength(CustomerPassword.MaxLength).WithMessage("كلمة المرور طويلة جداً")
            .When(r => r.CurrentPassword is not null);
    }
}

public sealed class RegisterDeviceRequestValidator : AbstractValidator<RegisterDeviceRequest>
{
    public RegisterDeviceRequestValidator()
    {
        RuleFor(r => r.DeviceId)
            .NotEmpty().WithMessage("معرّف الجهاز مطلوب")
            .MaximumLength(100).WithMessage("معرّف الجهاز طويل جداً");
        RuleFor(r => r.Platform).IsInEnum().WithMessage("نوع الجهاز غير صحيح");
        RuleFor(r => r.FcmToken).MaximumLength(4096).WithMessage("رمز الإشعارات طويل جداً");
    }
}
