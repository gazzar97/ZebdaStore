using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Abstractions;
using Zebda.Domain.Common;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Auth;

/// <summary>
/// <c>POST /auth/login/options</c>: whether the phone signs in with a password (D-055). Read-only: no lock, no write,
/// and the phone is not logged.
/// </summary>
internal sealed class GetLoginOptionsHandler(ICustomerRepository customers) : IQueryHandler<LoginOptionsRequest, Result<LoginOptionsResponse>>
{
    public async Task<Result<LoginOptionsResponse>> HandleAsync(LoginOptionsRequest query, CancellationToken cancellationToken)
    {
        var parsed = PhoneNumber.Parse(query.Phone);
        if (parsed.IsFailure)
        {
            return parsed.Error;
        }

        var passwordSet = await customers.HasPasswordByPhoneAsync(parsed.Value.E164, cancellationToken);
        return new LoginOptionsResponse(passwordSet);
    }
}
