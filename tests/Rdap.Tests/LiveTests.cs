using System.Net;

namespace Rdap.Tests;

/// <summary>
/// Smoke tests against the real IANA bootstrap and public RDAP servers.
/// CI runs them in a separate, non-blocking job: <c>--filter Category=Live</c>.
/// </summary>
[Trait("Category", "Live")]
public sealed class LiveTests
{
    [Fact]
    public async Task Domain()
    {
        using var client = new RdapClient();
        var domain = await client.GetDomainAsync("example.com");
        Assert.Equal("example.com", domain.LdhName, ignoreCase: true);
        Assert.NotNull(domain.FindEvent("registration")?.Date);
    }

    [Fact]
    public async Task Ip_network()
    {
        using var client = new RdapClient();
        var network = await client.GetIpNetworkAsync(IPAddress.Parse("192.0.2.1"));
        Assert.Equal("v4", network.IpVersion);
    }

    [Fact]
    public async Task Autnum()
    {
        using var client = new RdapClient();
        var autnum = await client.GetAutnumAsync(3333);
        Assert.True(autnum.StartAutnum <= 3333 && autnum.EndAutnum >= 3333);
    }
}
