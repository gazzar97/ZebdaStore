using System.Security.Cryptography;

namespace Zebda.Application.Identity.Admin;

/// <summary>One-time temporary passwords for new admins and resets (D-034).</summary>
public interface ITemporaryPasswordGenerator
{
    string Generate();
}

/// <summary>16 characters from an unambiguous alphabet with at least one upper, lower, digit and symbol.</summary>
internal sealed class TemporaryPasswordGenerator : ITemporaryPasswordGenerator
{
    public const int Length = 16;
    public const string Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    public const string Lower = "abcdefghijkmnpqrstuvwxyz";
    public const string Digits = "23456789";
    public const string Symbols = "!@#$%*-_+=?";

    private static readonly string All = Upper + Lower + Digits + Symbols;

    public string Generate()
    {
        var chars = new char[Length];
        chars[0] = Pick(Upper);
        chars[1] = Pick(Lower);
        chars[2] = Pick(Digits);
        chars[3] = Pick(Symbols);
        for (var i = 4; i < Length; i++)
        {
            chars[i] = Pick(All);
        }

        RandomNumberGenerator.Shuffle(chars.AsSpan());
        return new string(chars);
    }

    private static char Pick(string alphabet) => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
}
