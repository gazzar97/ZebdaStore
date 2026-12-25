using System.ComponentModel.DataAnnotations;

namespace Zebda.Application.Gamification.Groups;

/// <summary>Settings of group orders next to <see cref="FraudOptions"/>.</summary>
public sealed class GroupOrderOptions : IValidatableObject
{
    public const string SectionName = "Gamification";

    /// <summary>
    /// The public address of the join page, e.g. <c>https://example.com</c>. Empty = the API returns no <c>inviteUrl</c>. It stays empty on
    /// staging and production until the domain is known (P5 spec Q12).
    /// </summary>
    public string? InviteBaseUrl { get; set; }

    /// <summary>The link a friend opens, or <c>null</c> without an address.</summary>
    public string? InviteUrl(string inviteCode) =>
        string.IsNullOrWhiteSpace(InviteBaseUrl) ? null : $"{InviteBaseUrl.Trim().TrimEnd('/')}/g/{inviteCode}";

    /// <summary>A wrong address would only be noticed by the friends who open the link, so it stops the start.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(InviteBaseUrl) && !IsWebAddress(InviteBaseUrl.Trim()))
        {
            yield return new ValidationResult(
                $"{SectionName}:{nameof(InviteBaseUrl)} must be an absolute http or https address without user name, query and fragment.",
                [nameof(InviteBaseUrl)]);
        }
    }

    private static bool IsWebAddress(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && uri.UserInfo.Length == 0
        && !value.Contains('?', StringComparison.Ordinal)
        && !value.Contains('#', StringComparison.Ordinal);
}
