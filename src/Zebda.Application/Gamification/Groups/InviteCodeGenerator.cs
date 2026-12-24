using System.Security.Cryptography;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

internal sealed class InviteCodeGenerator : IInviteCodeGenerator
{
    public string Generate() => RandomNumberGenerator.GetString(InviteCode.Alphabet, InviteCode.Length);
}
