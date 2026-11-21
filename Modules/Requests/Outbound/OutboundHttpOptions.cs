using System.ComponentModel.DataAnnotations;
using System.Net;

namespace RelayFox.Api.Modules.Requests.Outbound;

public sealed class OutboundHttpOptions
{
    public const string SectionName = "Requests:Outbound";

    [Range(1, int.MaxValue)]
    public int DefaultTimeoutMs { get; init; } = 30_000;

    [Range(1, int.MaxValue)]
    public int MaxTimeoutMs { get; init; } = 120_000;

    [Range(0, 20)]
    public int MaxRedirects { get; init; } = 5;

    [Range(0, int.MaxValue)]
    public int MaxRequestBodyBytes { get; init; } = 1_048_576;

    [Range(0, int.MaxValue)]
    public int MaxResponseBodyBytes { get; init; } = 5_242_880;

    public string[] AllowedNetworks { get; init; } = [];

    public string[] AllowedHosts { get; init; } = [];

    public string[] SensitiveHeaders { get; init; } = [];

    public static IReadOnlyList<string> Validate(OutboundHttpOptions options)
    {
        var errors = new List<string>();
        if (options.DefaultTimeoutMs > options.MaxTimeoutMs)
        {
            errors.Add("DefaultTimeoutMs must not exceed MaxTimeoutMs.");
        }

        errors.AddRange(options.AllowedNetworks
            .Where(network => !network.Contains('/', StringComparison.Ordinal) || !IPNetwork.TryParse(network, out _))
            .Select(network => $"AllowedNetworks entry '{network}' is not a valid CIDR."));

        return errors;
    }
}
