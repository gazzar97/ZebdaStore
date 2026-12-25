namespace Zebda.Application.Identity.Contracts;

/// <summary>The first name out of <c>customers.full_name</c>, which is one field.</summary>
public static class CustomerFirstName
{
    /// <summary>So many digits are a phone number, which other people never see (08 §8).</summary>
    private const int PhoneDigits = 7;

    /// <summary>Words that are only half of a name.</summary>
    private static readonly string[] Prefixes = ["عبد", "أبو", "ابو", "أم", "ام", "رب"];

    /// <summary>
    /// The first word, with the next one as long as the last is a prefix (<c>عبد الرحمن</c>, <c>أبو عبد الله</c>). Empty without a name
    /// and for a phone number. The name of a deleted customer stays whole.
    /// </summary>
    public static string Of(string? fullName)
    {
        if (fullName == CustomerAnonymized.DeletedName)
        {
            return fullName;
        }

        var words = (fullName ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var name = string.Join(' ', words.Take(words.TakeWhile(w => Prefixes.Contains(w)).Count() + 1));

        // The digits of all words, because a phone number can be written in groups: 010 1234 5678.
        var digits = words.Sum(w => w.Count(char.IsDigit));
        return digits >= PhoneDigits && IsPartOfANumber(name) ? string.Empty : name;
    }

    /// <summary><c>010</c>, <c>(+20)</c> or a single <c>+</c>. A name in front of a phone number is not.</summary>
    private static bool IsPartOfANumber(string name) => name.Any(char.IsDigit) || !name.Any(char.IsLetter);
}
