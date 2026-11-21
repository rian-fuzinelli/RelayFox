using System.ComponentModel.DataAnnotations;

namespace RelayFox.Api.Modules.Webhooks.Options;

public sealed class WebhookInboxOptions
{
    public const string SectionName = "Webhooks";

    [Range(5, int.MaxValue)]
    public int DefaultTtlMinutes { get; init; } = 1440;

    [Range(5, int.MaxValue)]
    public int MaxTtlMinutes { get; init; } = 10080;

    [Range(0, int.MaxValue)]
    public int MaxBodyBytes { get; init; } = 1_048_576;

    [Required]
    [Url]
    public string PublicBaseUrl { get; init; } = string.Empty;
}
