using System.ComponentModel.DataAnnotations;
using Zebda.Application.Gamification.Groups;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Tests.Gamification;

/// <summary>P5 B3c: what a request may contain, and the address of the invite link.</summary>
public sealed class GroupRequestTests
{
    [Fact]
    public void Create_NeedsACampaign()
    {
        var validator = new CreateGroupOrderRequestValidator();

        validator.Validate(new CreateGroupOrderRequest(null)).Errors.ShouldHaveSingleItem().PropertyName.ShouldBe("CampaignId");
        validator.Validate(new CreateGroupOrderRequest(Guid.CreateVersion7())).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(999, true)]
    [InlineData(1_000, false)]
    [InlineData(-1, false)]
    public void Quantity_Is1To999_WithTheMessageOfTheAggregate(int quantity, bool valid)
    {
        var result = new SetGroupItemRequestValidator().Validate(new SetGroupItemRequest(quantity));

        result.Errors.Select(e => (e.PropertyName, e.ErrorMessage)).ShouldBe(valid ? [] : [("Quantity", GroupErrors.QuantityOutOfRange.FieldErrors!["quantity"][0])]);
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData(" ", null, true)]
    [InlineData("Open", GroupOrderStatus.Open, true)]
    [InlineData(" checkedout ", GroupOrderStatus.CheckedOut, true)]
    [InlineData("EXPIRED", GroupOrderStatus.Expired, true)]
    [InlineData("Cancelled", GroupOrderStatus.Cancelled, true)]
    [InlineData("0", null, false)]
    [InlineData("Closed", null, false)]
    public void Status_IsAName(string? value, GroupOrderStatus? expected, bool valid)
    {
        var query = new ListMyGroupOrdersQuery(Guid.CreateVersion7(), value);

        query.StatusFilter.ShouldBe(expected);
        new ListMyGroupOrdersQueryValidator().Validate(query).Errors.Select(e => e.PropertyName).ShouldBe(valid ? [] : ["Status"]);
    }

    [Theory]
    [InlineData(1, 20, null)]
    [InlineData(1, 100, null)]
    [InlineData(int.MaxValue, 1, null)]
    [InlineData(0, 20, "Page")]
    [InlineData(1, 0, "PageSize")]
    [InlineData(1, 101, "PageSize")]
    public void Pages_HaveTheUsualLimits(int page, int pageSize, string? field) =>
        new ListMyGroupOrdersQueryValidator().Validate(new ListMyGroupOrdersQuery(Guid.CreateVersion7(), null, page, pageSize)).Errors
            .Select(e => e.PropertyName).ShouldBe(field is null ? [] : [field]);

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("  ", null)]
    [InlineData("http://localhost:5082", "http://localhost:5082/g/K7M3QX9P")]
    [InlineData("https://zebda.test/", "https://zebda.test/g/K7M3QX9P")]
    [InlineData(" https://zebda.test// ", "https://zebda.test/g/K7M3QX9P")]
    [InlineData("https://zebda.test/app/", "https://zebda.test/app/g/K7M3QX9P")]
    public void InviteUrl_IsTheAddressAndTheCode(string? baseUrl, string? expected)
    {
        var options = new GroupOrderOptions { InviteBaseUrl = baseUrl };

        Validator.TryValidateObject(options, new ValidationContext(options), null, true).ShouldBeTrue();
        options.InviteUrl("K7M3QX9P").ShouldBe(expected);
    }

    [Theory]
    [InlineData("zebda.test")]
    [InlineData("/g")]
    [InlineData("ftp://zebda.test")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:secret@zebda.test")]
    [InlineData("https://zebda.test/?a=1")]
    [InlineData("https://zebda.test/?")]
    [InlineData("https://zebda.test/#top")]
    [InlineData("https://")]
    public void AnAddressFriendsCannotOpen_IsRefused_WithoutShowingIt(string baseUrl)
    {
        var options = new GroupOrderOptions { InviteBaseUrl = baseUrl };
        var errors = new List<ValidationResult>();

        Validator.TryValidateObject(options, new ValidationContext(options), errors, true).ShouldBeFalse();

        var message = errors.ShouldHaveSingleItem().ErrorMessage.ShouldNotBeNull();
        message.ShouldContain("Gamification:InviteBaseUrl");
        message.ShouldNotContain("secret");
    }
}
