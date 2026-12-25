using System.Net;
using Microsoft.Extensions.Options;

namespace RelayFox.Api.Modules.Requests.Outbound;

public sealed class DestinationPolicy
{
    private static readonly IPNetwork Nat64 = IPNetwork.Parse("64:ff9b::/96");
    private static readonly IPNetwork SixToFour = IPNetwork.Parse("2002::/16");

    private static readonly IPNetwork[] BlockedNetworks =
    [
        IPNetwork.Parse("0.0.0.0/8"),
        IPNetwork.Parse("10.0.0.0/8"),
        IPNetwork.Parse("100.64.0.0/10"),
        IPNetwork.Parse("127.0.0.0/8"),
        IPNetwork.Parse("169.254.0.0/16"),
        IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.0.0.0/24"),
        IPNetwork.Parse("192.0.2.0/24"),
        IPNetwork.Parse("192.168.0.0/16"),
        IPNetwork.Parse("198.18.0.0/15"),
        IPNetwork.Parse("198.51.100.0/24"),
        IPNetwork.Parse("203.0.113.0/24"),
        IPNetwork.Parse("224.0.0.0/4"),
        IPNetwork.Parse("240.0.0.0/4"),
        IPNetwork.Parse("::/96"),
        IPNetwork.Parse("::1/128"),
        IPNetwork.Parse("100::/64"),
        IPNetwork.Parse("2001:db8::/32"),
        IPNetwork.Parse("fc00::/7"),
        IPNetwork.Parse("fe80::/10"),
        IPNetwork.Parse("ff00::/8"),
    ];

    private readonly IPNetwork[] _allowedNetworks;
    private readonly HashSet<string> _allowedHosts;

    public DestinationPolicy(IOptions<OutboundHttpOptions> options)
    {
        _allowedNetworks = [.. options.Value.AllowedNetworks.Select(network => IPNetwork.Parse(network))];
        _allowedHosts = new HashSet<string>(options.Value.AllowedHosts, StringComparer.OrdinalIgnoreCase);
    }

    public bool IsHostAllowlisted(string host) => _allowedHosts.Contains(host);

    public bool IsAllowed(IPAddress address) =>
        CandidatesOf(address).All(candidate => IsAllowlisted(candidate) || !IsBlocked(candidate));

    private bool IsAllowlisted(IPAddress address) => _allowedNetworks.Any(network => network.Contains(address));

    private static bool IsBlocked(IPAddress address) => BlockedNetworks.Any(network => network.Contains(address));

    private static IEnumerable<IPAddress> CandidatesOf(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            yield return address.MapToIPv4();
            yield break;
        }

        yield return address;
        if (Nat64.Contains(address))
        {
            yield return new IPAddress(address.GetAddressBytes()[^4..]);
        }

        if (SixToFour.Contains(address))
        {
            yield return new IPAddress(address.GetAddressBytes()[2..6]);
        }
    }
}
