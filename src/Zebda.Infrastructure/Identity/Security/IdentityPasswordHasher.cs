using Microsoft.AspNetCore.Identity;
using Zebda.Application.Identity.Abstractions;
using Zebda.Domain.Identity;

namespace Zebda.Infrastructure.Identity.Security;

/// <summary>ASP.NET Core Identity <see cref="PasswordHasher{TUser}"/> (PBKDF2); the Identity namespace stays out of Application.</summary>
internal sealed class IdentityPasswordHasher : Application.Identity.Abstractions.IPasswordHasher
{
    private readonly PasswordHasher<AdminUser> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(null!, password);

    public PasswordCheck Verify(string passwordHash, string password)
    {
        try
        {
            return _hasher.VerifyHashedPassword(null!, passwordHash, password) switch
            {
                PasswordVerificationResult.Success => PasswordCheck.Success,
                PasswordVerificationResult.SuccessRehashNeeded => PasswordCheck.SuccessRehashNeeded,
                _ => PasswordCheck.Failed,
            };
        }
        catch (FormatException)
        {
            return PasswordCheck.Failed;
        }
    }
}
