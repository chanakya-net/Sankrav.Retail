using System.ComponentModel.DataAnnotations;

namespace Sankrav.Retail.Api.Options;

public sealed class AppOptions
{
    public const string SectionName = "App";

    [Required]
    public string BaseUrl { get; init; } = string.Empty;
}
