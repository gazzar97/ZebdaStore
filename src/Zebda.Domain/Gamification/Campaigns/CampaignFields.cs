using Zebda.Domain.Common;

namespace Zebda.Domain.Gamification.Campaigns;

/// <summary>Everything an admin sends for a campaign (06 §3.5). Compared by value, <see cref="Rules"/> included.</summary>
public sealed record CampaignValues(
    string Name,
    string Title,
    string Description,
    Guid? BannerImageId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int Priority,
    long? BudgetLimit,
    CampaignRules? Rules);

/// <summary>Clean-up and checks of the fields outside <c>rules</c>, without a database.</summary>
public static class CampaignFields
{
    public const string RulesRequired = "هذا الجزء من قواعد الحملة مطلوب";

    /// <summary>The same text as <c>FreeTextRules.InvalidCharacter</c> of the Application layer.</summary>
    public const string InvalidCharacter = "النص يحتوي على رمز غير مسموح به";

    private const int MaxDescriptionLength = 500;
    private const int MaxPriority = 1000;
    private const long MaxBudget = 10_000_000_000;

    /// <summary>
    /// Trimmed text (inner spaces of name and title collapsed, <c>null</c> as empty) and UTC dates cut to microseconds,
    /// as PostgreSQL stores them. Checks and comparisons need clean values.
    /// </summary>
    public static CampaignValues Clean(CampaignValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return values with
        {
            Name = Collapse(values.Name),
            Title = Collapse(values.Title),
            Description = values.Description?.Trim() ?? string.Empty,
            StartsAt = UtcTime.ToStored(values.StartsAt),
            EndsAt = UtcTime.ToStored(values.EndsAt),
        };
    }

    /// <summary>Every error of the clean <paramref name="values"/> except <see cref="CampaignValues.Rules"/>.</summary>
    public static IReadOnlyList<FieldError> Validate(CampaignValues values, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(values);

        var errors = new List<FieldError>();
        Check(values.Name.Length is >= 2 and <= 100, "name", "اسم الحملة يجب أن يكون بين 2 و100 حرف");
        Check(values.Title.Length is >= 2 and <= 80, "title", "عنوان الحملة يجب أن يكون بين 2 و80 حرف");
        Check(values.Description.Length <= MaxDescriptionLength, "description", "وصف الحملة يجب ألا يزيد عن 500 حرف");
        foreach (var (field, text) in new[] { ("name", values.Name), ("title", values.Title), ("description", values.Description) })
        {
            // PostgreSQL cannot store U+0000.
            Check(!text.Contains('\0', StringComparison.Ordinal), field, InvalidCharacter);
        }

        Check(values.StartsAt != default, "startsAt", "تاريخ البداية مطلوب");
        if (values.EndsAt == default)
        {
            errors.Add(new("endsAt", "تاريخ النهاية مطلوب"));
        }
        else
        {
            Check(values.EndsAt > values.StartsAt, "endsAt", "تاريخ النهاية يجب أن يكون بعد تاريخ البداية");
            Check(values.EndsAt > now, "endsAt", "تاريخ النهاية يجب أن يكون في المستقبل");
        }

        Check(values.Priority is >= 0 and <= MaxPriority, "priority", "الأولوية يجب أن تكون بين 0 و1000");
        Check(values.BudgetLimit is null or (>= 1 and <= MaxBudget), "budgetLimit", "الميزانية يجب أن تكون أكبر من صفر ولا تزيد عن 100,000,000 جنيه");
        return errors;

        void Check(bool valid, string field, string message)
        {
            if (!valid)
            {
                errors.Add(new(field, message));
            }
        }
    }

    /// <summary>How long the campaign runs; <c>null</c> when a date is missing or the end is not after the start.</summary>
    public static TimeSpan? DurationOf(CampaignValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return values.StartsAt != default && values.EndsAt > values.StartsAt ? values.EndsAt - values.StartsAt : null;
    }

    private static string Collapse(string? text) =>
        string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
