using System.Net;
using Lod.LlmGateway.Gateway.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Lod.LlmGateway.Gateway.Tests;

public sealed class ForwardedHeadersConfigurationExtensionsTests
{
    private const string TrustedNetwork = "192.0.2.0/24";
    private const string TrustedPeer = "192.0.2.5";
    private const string UntrustedPeer = "198.51.100.5";
    private const string Client = "203.0.113.9";

    [Theory]
    [InlineData(TrustedPeer)]
    [InlineData("::ffff:" + TrustedPeer)]
    public async Task TrustedPeer_SetsClientAddressAndScheme(string peer)
    {
        HttpContext context = await Send(peer, Client, [TrustedNetwork]);

        Assert.Equal(IPAddress.Parse(Client), context.Connection.RemoteIpAddress);
        Assert.Equal("https", context.Request.Scheme);
    }

    [Theory]
    [InlineData(UntrustedPeer)]
    [InlineData("::ffff:" + UntrustedPeer)]
    public async Task UntrustedPeer_IsIgnored(string peer)
    {
        HttpContext context = await Send(peer, Client, [TrustedNetwork]);

        Assert.Equal(IPAddress.Parse(peer), context.Connection.RemoteIpAddress);
        Assert.Equal("http", context.Request.Scheme);
    }

    [Fact]
    public async Task SpoofedLeftmostAddress_IsIgnored()
    {
        HttpContext context = await Send(TrustedPeer, $"192.0.2.77, 10.0.0.1, {Client}", [TrustedNetwork]);

        Assert.Equal(IPAddress.Parse(Client), context.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task ForwardedHost_IsIgnored()
    {
        HttpContext context = await Send(TrustedPeer, Client, [TrustedNetwork]);

        Assert.Equal("service.example", context.Request.Host.Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NoConfiguredNetworks_TrustsLoopbackOnly(bool listsClearedElsewhere)
    {
        HttpContext proxied = await Send(TrustedPeer, Client, [], listsClearedElsewhere);
        HttpContext loopback = await Send("127.0.0.1", Client, [], listsClearedElsewhere);

        Assert.Equal(IPAddress.Parse(TrustedPeer), proxied.Connection.RemoteIpAddress);
        Assert.Equal(IPAddress.Parse(Client), loopback.Connection.RemoteIpAddress);
    }

    [Fact]
    public async Task EmptyJsonList_TrustsLoopbackOnly()
    {
        using MemoryStream json = new("""{"ForwardedHeaders":{"TrustedNetworks":[]}}"""u8.ToArray());
        IConfiguration configuration = new ConfigurationBuilder().AddJsonStream(json).Build();

        HttpContext context = await Send(TrustedPeer, Client, configuration, listsClearedElsewhere: false);

        Assert.Equal(IPAddress.Parse(TrustedPeer), context.Connection.RemoteIpAddress);
    }

    [Theory]
    [InlineData("")]
    [InlineData("192.0.2.1")]
    [InlineData("192.0.2.0/33")]
    [InlineData("not-a-network")]
    public void InvalidNetwork_FailsRegistration(string network)
    {
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddConfiguredForwardedHeaders(Configuration([network])));
    }

    [Fact]
    public void NetworksGivenAsOneString_FailsRegistration()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new("ForwardedHeaders:TrustedNetworks", TrustedNetwork)])
            .Build();

        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddConfiguredForwardedHeaders(configuration));
    }

    private static Task<HttpContext> Send(string peer, string forwardedFor, string[] networks, bool listsClearedElsewhere = false) =>
        Send(peer, forwardedFor, Configuration(networks), listsClearedElsewhere);

    private static async Task<HttpContext> Send(string peer, string forwardedFor, IConfiguration configuration, bool listsClearedElsewhere)
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddConfiguredForwardedHeaders(configuration);

        if (listsClearedElsewhere)
        {
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.KnownIPNetworks.Clear();
                options.KnownProxies.Clear();
            });
        }

        await using ServiceProvider provider = services.BuildServiceProvider();
        ApplicationBuilder app = new(provider);
        app.UseForwardedHeaders();
        app.Run(_ => Task.CompletedTask);

        DefaultHttpContext context = new();
        context.Connection.RemoteIpAddress = IPAddress.Parse(peer);
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("service.example");
        context.Request.Headers["X-Forwarded-For"] = forwardedFor;
        context.Request.Headers["X-Forwarded-Proto"] = "https";
        context.Request.Headers["X-Forwarded-Host"] = "spoofed.example";
        await app.Build()(context);

        return context;
    }

    private static IConfiguration Configuration(string[] networks) => new ConfigurationBuilder()
        .AddInMemoryCollection(networks.Select((network, index) =>
            new KeyValuePair<string, string?>($"ForwardedHeaders:TrustedNetworks:{index}", network)))
        .Build();
}
