using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace RelayFox.Api.Shared.Hosting;

public static class ForwardedHeadersExtensions
{
    public const string SectionName = "ForwardedHeaders";

    /// <summary>
    /// Trusts X-Forwarded-For/Proto. With no <c>ForwardedHeaders:KnownProxies</c> or
    /// <c>ForwardedHeaders:KnownNetworks</c> configured, only loopback proxies are trusted (framework default).
    /// When either list is set, it replaces the default and only those addresses are trusted.
    /// </summary>
    public static IServiceCollection AddRelayFoxForwardedHeaders(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var proxies = section.GetSection("KnownProxies").Get<string[]>() ?? [];
        var networks = section.GetSection("KnownNetworks").Get<string[]>() ?? [];

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

            if (proxies.Length == 0 && networks.Length == 0)
            {
                return;
            }

            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            foreach (var proxy in proxies)
            {
                options.KnownProxies.Add(IPAddress.Parse(proxy));
            }

            foreach (var network in networks)
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }
        });

        return services;
    }
}
