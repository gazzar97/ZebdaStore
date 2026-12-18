using FluentValidation;

namespace Zebda.Application.Notifications.Inbox;

/// <summary>
/// 06 §2.2: exactly one of <c>ids</c> (1–50 ids) or <c>all: true</c>; anything else → <c>400</c> with the error on
/// <c>ids</c>. <c>all: false</c> counts as absent.
/// </summary>
public sealed class MarkNotificationsReadRequestValidator : AbstractValidator<MarkNotificationsReadRequest>
{
    public const int MaxIds = 50;

    public const string BothMessage = "أرسل معرفات الإشعارات أو اختر تعليم الكل كمقروء، وليس الاثنين";

    public const string NeitherMessage = "اختر الإشعارات المطلوب تعليمها كمقروءة";

    public static readonly string CountMessage = $"عدد الإشعارات يجب أن يكون بين 1 و{MaxIds}";

    public MarkNotificationsReadRequestValidator()
    {
        RuleFor(r => r.Ids)
            .Cascade(CascadeMode.Stop)
            .Must((r, ids) => !(ids is not null && r.All == true)).WithMessage(BothMessage)
            .Must((r, ids) => ids is not null || r.All == true).WithMessage(NeitherMessage)
            .Must(ids => ids is null || ids.Count is >= 1 and <= MaxIds).WithMessage(CountMessage);
    }
}
