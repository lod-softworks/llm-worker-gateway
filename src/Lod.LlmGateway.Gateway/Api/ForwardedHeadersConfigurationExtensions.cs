using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Lod.LlmGateway.Gateway.Api;

public static class ForwardedHeadersConfigurationExtensions
{
    private const string TrustedNetworksKey = "ForwardedHeaders:TrustedNetworks";

    /// <summary>
    /// Accepts X-Forwarded-For and X-Forwarded-Proto from loopback and the CIDR networks listed in configuration.
    /// </summary>
    public static IServiceCollection AddConfiguredForwardedHeaders(this IServiceCollection services, IConfiguration configuration)
    {
        List<System.Net.IPNetwork> trustedNetworks = ReadTrustedNetworks(configuration.GetSection(TrustedNetworksKey));

        // Runs after ASPNETCORE_FORWARDEDHEADERS_ENABLED, which empties both lists and so trusts every sender.
        return services.PostConfigure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;

            options.KnownProxies.Clear();
            options.KnownProxies.Add(IPAddress.IPv6Loopback);
            options.KnownIPNetworks.Clear();
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("127.0.0.0/8"));

            foreach (System.Net.IPNetwork network in trustedNetworks)
            {
                options.KnownIPNetworks.Add(network);
            }
        });
    }

    private static List<System.Net.IPNetwork> ReadTrustedNetworks(IConfigurationSection section)
    {
        if (!string.IsNullOrEmpty(section.Value))
        {
            throw new InvalidOperationException($"'{section.Path}' must be a list of CIDR networks.");
        }

        List<System.Net.IPNetwork> networks = [];

        foreach (IConfigurationSection entry in section.GetChildren())
        {
            if (!System.Net.IPNetwork.TryParse(entry.Value, out System.Net.IPNetwork network))
            {
                throw new InvalidOperationException($"'{entry.Path}' value '{entry.Value}' is not a valid CIDR network, such as 192.0.2.0/24.");
            }

            networks.Add(network);
        }

        return networks;
    }
}
