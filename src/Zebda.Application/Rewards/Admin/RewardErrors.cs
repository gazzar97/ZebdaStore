using Zebda.Domain.Common;

namespace Zebda.Application.Rewards.Admin;

/// <summary>Error codes of the rewards admin (06 §1.1).</summary>
public static class RewardErrors
{
    public static readonly Error InsufficientBalance =
        Error.Conflict("rewards.insufficient_balance", "رصيد العميل لا يكفي لهذا الخصم");

    /// <summary>Generic <c>common.not_found</c>: unknown customer.</summary>
    public static readonly Error CustomerNotFound =
        Error.NotFound("common.not_found", "العنصر المطلوب غير موجود");

    /// <summary>Generic <c>common.idempotency_key_reused</c>: the ledger already holds another adjustment with this key.</summary>
    public static readonly Error IdempotencyKeyReused =
        Error.Unprocessable("common.idempotency_key_reused", "تم استخدام مفتاح منع التكرار نفسه مع طلب مختلف");
}
