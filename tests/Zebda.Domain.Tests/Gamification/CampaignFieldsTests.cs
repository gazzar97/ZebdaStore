using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Campaigns;
using static Zebda.Domain.Tests.Gamification.CampaignTestData;

namespace Zebda.Domain.Tests.Gamification;

/// <summary>P5 B1 AC 3 and 12: clean-up and limits of the fields outside <c>rules</c>.</summary>
public class CampaignFieldsTests
{
    private const string NameText = "اسم الحملة يجب أن يكون بين 2 و100 حرف";
    private const string TitleText = "عنوان الحملة يجب أن يكون بين 2 و80 حرف";
    private const string DescriptionText = "وصف الحملة يجب ألا يزيد عن 500 حرف";
    private const string BadCharacter = "النص يحتوي على رمز غير مسموح به";
    private const string AfterStart = "تاريخ النهاية يجب أن يكون بعد تاريخ البداية";
    private const string InFuture = "تاريخ النهاية يجب أن يكون في المستقبل";

    private static void Fails(CampaignValues values, string path, params string[] texts) =>
        CampaignFields.Validate(CampaignFields.Clean(values), Now).ShouldBe(texts.Select(t => new FieldError(path, t)));

    private static void Passes(CampaignValues values) => CampaignFields.Validate(CampaignFields.Clean(values), Now).ShouldBeEmpty();

    private static string Text(int length) => new('س', length);

    [Fact]
    public void Clean_TrimsText_AndCollapsesNameAndTitleOnly()
    {
        var clean = CampaignFields.Clean(Values() with { Name = "  حملة \t  الشتاء ", Title = " اطلب   مع\nصحابك ", Description = "  سطر أول\n\n  سطر  ثاني \n" });

        clean.Name.ShouldBe("حملة الشتاء");
        clean.Title.ShouldBe("اطلب مع صحابك");
        clean.Description.ShouldBe("سطر أول\n\n  سطر  ثاني");
        CampaignFields.Clean(Values() with { Name = null!, Title = null!, Description = null! }).ShouldBe(Values() with { Name = "", Title = "", Description = "" });
    }

    [Fact]
    public void Clean_ConvertsDatesToUtc_AndCutsThemToMicroseconds()
    {
        var cairo = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.FromHours(2)).AddTicks(12_345_679);

        var clean = CampaignFields.Clean(Values(cairo, cairo.AddDays(1)));

        clean.StartsAt.Offset.ShouldBe(TimeSpan.Zero);
        clean.StartsAt.ShouldBe(new DateTimeOffset(2026, 12, 25, 10, 0, 0, TimeSpan.Zero).AddTicks(12_345_670));
        clean.EndsAt.Offset.ShouldBe(TimeSpan.Zero);
        CampaignFields.DurationOf(clean).ShouldBe(TimeSpan.FromDays(1));
    }

    [Fact]
    public void Texts_HaveTheirLengths()
    {
        Fails(Values() with { Name = " س " }, "name", NameText);
        Fails(Values() with { Name = null! }, "name", NameText);
        Passes(Values() with { Name = Text(2) });
        Passes(Values() with { Name = Text(100) });
        Fails(Values() with { Name = Text(101) }, "name", NameText);
        Fails(Values() with { Title = Text(1) }, "title", TitleText);
        Passes(Values() with { Title = Text(2) });
        Passes(Values() with { Title = Text(80) });
        Fails(Values() with { Title = Text(81) }, "title", TitleText);
        Passes(Values() with { Description = null! });
        Passes(Values() with { Description = Text(500) });
        Fails(Values() with { Description = Text(501) }, "description", DescriptionText);
    }

    [Fact]
    public void Texts_RefuseNul()
    {
        Fails(Values() with { Name = "حم\0لة" }, "name", BadCharacter);
        Fails(Values() with { Title = "حم\0لة" }, "title", BadCharacter);
        Fails(Values() with { Description = "حم\0لة" }, "description", BadCharacter);
    }

    [Fact]
    public void Dates_ArePresent_Ordered_AndTheEndIsInTheFuture()
    {
        Fails(Values() with { StartsAt = default }, "startsAt", "تاريخ البداية مطلوب");
        Fails(Values() with { EndsAt = default }, "endsAt", "تاريخ النهاية مطلوب");
        Fails(Values(Now.AddDays(1), Now.AddDays(1)), "endsAt", AfterStart);
        Passes(Values(Now.AddDays(1), Now.AddDays(1) + Microsecond));
        Fails(Values(endsAt: Now), "endsAt", InFuture);
        Passes(Values(endsAt: Now + Microsecond));
        Fails(Values(Now, Now), "endsAt", AfterStart, InFuture);
    }

    [Fact]
    public void Duration_IsUnknownWhenTheDatesAreWrong()
    {
        CampaignFields.DurationOf(Values() with { StartsAt = default }).ShouldBeNull();
        CampaignFields.DurationOf(Values() with { EndsAt = default }).ShouldBeNull();
        CampaignFields.DurationOf(Values(Now, Now)).ShouldBeNull();
        CampaignFields.DurationOf(Values(Now, Now + Microsecond)).ShouldBe(Microsecond);
    }

    [Fact]
    public void PriorityAndBudget_HaveTheirRanges()
    {
        const string Priority = "الأولوية يجب أن تكون بين 0 و1000";
        const string Budget = "الميزانية يجب أن تكون أكبر من صفر ولا تزيد عن 100,000,000 جنيه";
        Fails(Values() with { Priority = -1 }, "priority", Priority);
        Passes(Values() with { Priority = 0 });
        Passes(Values() with { Priority = 1000 });
        Fails(Values() with { Priority = 1001 }, "priority", Priority);
        Fails(Values() with { BudgetLimit = 0 }, "budgetLimit", Budget);
        Passes(Values() with { BudgetLimit = null });
        Passes(Values() with { BudgetLimit = 1 });
        Passes(Values() with { BudgetLimit = 10_000_000_000 });
        Fails(Values() with { BudgetLimit = 10_000_000_001 }, "budgetLimit", Budget);
    }

    [Fact]
    public void SeveralErrors_ComeBackTogether() =>
        CampaignFields.Validate(new CampaignValues("", "", Text(501), null, default, default, -1, 0, null), Now)
            .Select(e => e.Field).ShouldBe(["name", "title", "description", "startsAt", "endsAt", "priority", "budgetLimit"], ignoreOrder: true);
}
