namespace Zebda.Domain.Gamification.Groups;

/// <summary>Invite codes: 8 characters of Crockford base32, which has no <c>I</c>, <c>L</c>, <c>O</c> and <c>U</c>.</summary>
public static class InviteCode
{
    public const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    public const int Length = 8;

    /// <summary>The stored form of a code as a person types it: <c>O</c> is read as 0, <c>I</c> and <c>L</c> as 1.</summary>
    /// <returns><c>null</c> when it cannot be a code, so nobody needs to look it up.</returns>
    public static string? Normalize(string? input)
    {
        if (input is null)
        {
            return null;
        }

        var code = input.Trim().ToUpperInvariant().Replace('O', '0').Replace('I', '1').Replace('L', '1');
        return code.Length == Length && code.All(Alphabet.Contains) ? code : null;
    }
}
