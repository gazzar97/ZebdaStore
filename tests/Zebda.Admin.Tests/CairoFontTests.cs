using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Zebda.Tests.Shared;

namespace Zebda.Admin.Tests;

/// <summary>DS A10: the self-hosted Cairo subset stays small, matches its documented checksum and ships with its licence.</summary>
public sealed partial class CairoFontTests
{
    private const long MaxBytes = 120 * 1024;

    private static readonly string FontFolder = RepositoryRoot.File("src", "Zebda.Ui", "wwwroot", "fonts", "cairo");

    private static string Readme => File.ReadAllText(Path.Combine(FontFolder, "README.md"));

    [Fact]
    public void Woff2_IsAtMost120KB_AndIsAWoff2File()
    {
        var path = Path.Combine(FontFolder, "Cairo-Variable.woff2");
        var bytes = File.ReadAllBytes(path);

        bytes.LongLength.ShouldBeLessThanOrEqualTo(MaxBytes);
        System.Text.Encoding.ASCII.GetString(bytes, 0, 4).ShouldBe("wOF2");
        Readme.ShouldContain($"{bytes.LongLength} bytes");
    }

    [Fact]
    public void Readme_Sha256_MatchesTheFile()
    {
        var actual = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(FontFolder, "Cairo-Variable.woff2"))));

        var documented = Sha256().Match(Readme);
        documented.Success.ShouldBeTrue("README.md must record the SHA-256 of the woff2");
        documented.Groups["hash"].Value.ShouldBe(actual);
    }

    [Fact]
    public void Readme_RecordsSourceVersionRangesToolAndCommand()
    {
        var readme = Readme;

        readme.ShouldContain("3.130");
        foreach (var range in new[] { "U+0020-00FF", "U+0600-06FF", "U+0750-077F", "U+08A0-08FF", "U+FB50-FDFF", "U+FE70-FEFF", "U+200C-200F", "U+2010-2027", "U+2066-2069" })
        {
            readme.ShouldContain(range);
        }

        ToolVersion().IsMatch(readme).ShouldBeTrue("README.md must record the tool version");
        readme.ShouldContain("pyftsubset");
        readme.ShouldContain("--flavor=woff2");
        readme.ShouldContain("slnt=0");
    }

    [Fact]
    public void Licence_ShipsNextToTheFont()
    {
        var licence = File.ReadAllText(Path.Combine(FontFolder, "OFL.txt"));

        licence.ShouldContain("SIL OPEN FONT LICENSE Version 1.1");
        licence.ShouldContain("Cairo");
    }

    [Fact]
    public void FontFaceWeightRange_MatchesTheReadme()
    {
        var css = File.ReadAllText(RepositoryRoot.File("src", "Zebda.Ui", "wwwroot", "zebda-tokens.css"));

        css.ShouldContain("font-weight: 200 1000;");
        Readme.ShouldContain("`wght` 200–1000");
    }

    [GeneratedRegex(@"SHA-256:\*\*\s*`(?<hash>[0-9a-f]{64})`")]
    private static partial Regex Sha256();

    [GeneratedRegex(@"fontTools \d+\.\d+\.\d+")]
    private static partial Regex ToolVersion();
}
