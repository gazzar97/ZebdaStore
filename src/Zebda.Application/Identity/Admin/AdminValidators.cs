using FluentValidation;
using Zebda.Application.Common.Paging;
using Zebda.Application.Common.Validation;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Identity.Profile;

namespace Zebda.Application.Identity.Admin;

public sealed class AdminLoginRequestValidator : AbstractValidator<AdminLoginRequest>
{
    public AdminLoginRequestValidator()
    {
        RuleFor(r => r.Email).NotEmpty().WithMessage("البريد الإلكتروني مطلوب").MaximumLength(254).WithMessage("البريد الإلكتروني غير صحيح");
        RuleFor(r => r.Password).NotEmpty().WithMessage("كلمة المرور مطلوبة").MaximumLength(256).WithMessage("كلمة المرور طويلة جداً");
    }
}

public sealed class AdminRefreshRequestValidator : AbstractValidator<AdminRefreshRequest>
{
    public AdminRefreshRequestValidator()
    {
        RuleFor(r => r.RefreshToken).NotEmpty().WithMessage("رمز التجديد مطلوب").MaximumLength(200).WithMessage("رمز التجديد غير صحيح");
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public const int MinLength = 12;
    public const int MaxLength = 128;

    public ChangePasswordRequestValidator()
    {
        RuleFor(r => r.CurrentPassword).NotEmpty().WithMessage("كلمة المرور الحالية مطلوبة");
        RuleFor(r => r.NewPassword)
            .NotEmpty().WithMessage("كلمة المرور الجديدة مطلوبة")
            .Length(MinLength, MaxLength).WithMessage($"كلمة المرور الجديدة يجب أن تكون بين {MinLength} و{MaxLength} حرفاً")
            .NotEqual(r => r.CurrentPassword).WithMessage(ChangeAdminPasswordHandler.SamePasswordMessage);
    }
}

public sealed class CreateAdminUserRequestValidator : AbstractValidator<CreateAdminUserRequest>
{
    public CreateAdminUserRequestValidator()
    {
        RuleFor(r => r.Email)
            .Must(email => email is not null && email.Trim().Length <= UpdateMeRequestValidator.MaxEmailLength && UpdateMeRequestValidator.IsValidEmail(email.Trim().ToLowerInvariant()))
            .WithMessage("البريد الإلكتروني غير صحيح");
        RuleFor(r => r.FullName).Must(BeAValidName).WithMessage(AdminNames.InvalidMessage);
        RuleFor(r => r.RoleIds).NotNull().WithMessage("الأدوار مطلوبة");
    }

    internal static bool BeAValidName(string? name) => name is not null && name.Trim().Length is >= 2 and <= 100;
}

public sealed class UpdateAdminUserRequestValidator : AbstractValidator<UpdateAdminUserRequest>
{
    public UpdateAdminUserRequestValidator()
    {
        RuleFor(r => r.FullName).Must(CreateAdminUserRequestValidator.BeAValidName).WithMessage(AdminNames.InvalidMessage);
        RuleFor(r => r.RoleIds).NotNull().WithMessage("الأدوار مطلوبة");
    }
}

public sealed class RoleRequestValidator : AbstractValidator<RoleRequest>
{
    public RoleRequestValidator()
    {
        RuleFor(r => r.Name)
            .Must(name => name is not null && name.Trim().Length is >= 2 and <= 50)
            .WithMessage("اسم الدور يجب أن يكون بين 2 و50 حرفاً");
        RuleFor(r => r.Description).MaximumLength(500).WithMessage("الوصف طويل جداً");
        RuleFor(r => r.Permissions).NotNull().WithMessage("الصلاحيات مطلوبة");
        RuleForEach(r => r.Permissions)
            .Must(Permissions.IsKnown)
            .WithMessage("صلاحية غير معروفة");
    }
}

public sealed class ListAdminUsersQueryValidator : AbstractValidator<ListAdminUsersQuery>
{
    public ListAdminUsersQueryValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1).WithMessage("رقم الصفحة غير صحيح");
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize).WithMessage($"حجم الصفحة يجب أن يكون بين 1 و{Paging.MaxPageSize}");
        RuleFor(q => q.Q!)
            .MaximumLength(200).WithMessage("نص البحث طويل جداً")
            .StorableText()
            .When(q => q.Q is not null);
    }
}

internal static class AdminNames
{
    public const string InvalidMessage = "الاسم يجب أن يكون بين 2 و100 حرف";
}
