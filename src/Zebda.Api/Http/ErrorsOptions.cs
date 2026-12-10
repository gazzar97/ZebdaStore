using System.ComponentModel.DataAnnotations;

namespace Zebda.Api.Http;

/// <summary>Problem Details settings (section <c>Errors</c>).</summary>
public sealed class ErrorsOptions
{
    public const string SectionName = "Errors";

    /// <summary>Base of the Problem Details <c>type</c> URI; the error code is appended.</summary>
    [Required]
    [Url]
    public string TypeBaseUri { get; set; } = "https://zebda.example/errors/";
}
