using FluentValidation;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Auth;

public sealed class RequestOtpRequestValidator : AbstractValidator<RequestOtpRequest>
{
    public RequestOtpRequestValidator()
    {
        RuleFor(r => r.Phone)
            .Must(phone => PhoneNumber.Parse(phone).IsSuccess)
            .WithMessage(PhoneNumber.InvalidMessage);
    }
}

public sealed class VerifyOtpRequestValidator : AbstractValidator<VerifyOtpRequest>
{
    public VerifyOtpRequestValidator()
    {
        RuleFor(r => r.ChallengeId).NotEmpty().WithMessage("رقم التحقق مطلوب");
        RuleFor(r => r.Code)
            .Must(code => OtpCode.Normalize(code) is not null)
            .WithMessage("رمز التحقق يجب أن يتكون من 6 أرقام");
        RuleFor(r => r.DeviceId)
            .NotEmpty().WithMessage("معرّف الجهاز مطلوب")
            .MaximumLength(100).WithMessage("معرّف الجهاز طويل جداً");
        RuleFor(r => r.Platform).IsInEnum().WithMessage("نوع الجهاز غير صحيح");
    }
}

public sealed class RefreshTokenRequestValidator : AbstractValidator<RefreshTokenRequest>
{
    public RefreshTokenRequestValidator()
    {
        RuleFor(r => r.RefreshToken).NotEmpty().WithMessage("رمز التجديد مطلوب").MaximumLength(200).WithMessage("رمز التجديد غير صحيح");
        RuleFor(r => r.DeviceId)
            .NotEmpty().WithMessage("معرّف الجهاز مطلوب")
            .MaximumLength(100).WithMessage("معرّف الجهاز طويل جداً");
    }
}

/// <summary>OTP code normalisation: Arabic-Indic digits → ASCII; exactly 6 digits.</summary>
public static class OtpCode
{
    public const int Length = 6;

    /// <returns>The ASCII code, or <c>null</c> when the input isn't 6 digits.</returns>
    public static string? Normalize(string? input)
    {
        if (input is null)
        {
            return null;
        }

        Span<char> buffer = stackalloc char[Length];
        var count = 0;
        foreach (var c in input.Trim())
        {
            var digit = c switch
            {
                >= '0' and <= '9' => c,
                >= '٠' and <= '٩' => (char)('0' + (c - '٠')),
                >= '۰' and <= '۹' => (char)('0' + (c - '۰')),
                _ => '\0',
            };
            if (digit == '\0' || count == Length)
            {
                return null;
            }

            buffer[count++] = digit;
        }

        return count == Length ? new string(buffer) : null;
    }
}
