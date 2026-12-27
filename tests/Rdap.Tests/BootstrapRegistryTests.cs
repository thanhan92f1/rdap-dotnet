using System.Net;
using Rdap.Bootstrap;

namespace Rdap.Tests;

public sealed class BootstrapRegistryTests
{
    private static BootstrapRegistry Load(BootstrapRegistryKind kind, string file) =>
        BootstrapRegistry.Parse(kind, FakeServer.Fixture(file));

    [Theory]
    [InlineData("example.com", "https://rdap.example.net/rdap/")]
    [InlineData("EXAMPLE.NET.", "https://rdap.example.net/rdap/")]
    [InlineData("www.example.co.uk", "https://rdap.example.org/co-uk/")]
    [InlineData("example.uk", "https://rdap.example.org/uk/")]
    [InlineData("xn--bcher-kva.example", "https://rdap.example.net/example-tld/")]
    [InlineData("example.org", "https://rdap.example.org/org/")]
    public void Dns_uses_the_longest_matching_suffix_and_prefers_https(string name, string expected)
    {
        var servers = Load(BootstrapRegistryKind.Dns, "bootstrap-dns.json").FindDomain(name);
        Assert.Equal(expected, servers[0].AbsoluteUri);
    }

    [Fact]
    public void Dns_keeps_http_as_a_fallback()
    {
        var servers = Load(BootstrapRegistryKind.Dns, "bootstrap-dns.json").FindDomain("example.co.uk");
        Assert.Equal(new[] { "https://rdap.example.org/co-uk/", "http://rdap.example.org/co-uk/" }, servers.Select(s => s.AbsoluteUri));
    }

    [Theory]
    [InlineData("example.invalid")]
    [InlineData("broken")]
    [InlineData("localhost")]
    public void Dns_without_a_service_is_empty(string name)
    {
        Assert.Empty(Load(BootstrapRegistryKind.Dns, "bootstrap-dns.json").FindDomain(name));
    }

    [Theory]
    [InlineData("192.0.2.1", 32, "https://rdap.example.net/test-net-1/")]
    [InlineData("192.0.2.0", 25, "https://rdap.example.net/test-net-1/")]
    [InlineData("192.0.3.1", 32, "https://rdap.example.net/v4/")]
    [InlineData("192.0.0.0", 16, "https://rdap.example.net/v4/")]
    [InlineData("203.0.113.9", 32, "https://rdap.example.net/test-net-2-3/")]
    [InlineData("2001:db8::1", 128, "https://rdap.example.net/v6-doc/")]
    [InlineData("2001:db8:1::", 48, "https://rdap.example.net/v6-doc/")]
    [InlineData("2001:470::1", 128, "https://rdap.example.net/v6/")]
    public void Ip_uses_the_longest_matching_prefix(string address, int length, string expected)
    {
        var ip = IPAddress.Parse(address);
        var file = ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? "bootstrap-ipv4.json" : "bootstrap-ipv6.json";
        var kind = file == "bootstrap-ipv4.json" ? BootstrapRegistryKind.IPv4 : BootstrapRegistryKind.IPv6;
        Assert.Equal(expected, Load(kind, file).FindAddress(ip, length)[0].AbsoluteUri);
    }

    [Theory]
    [InlineData("10.0.0.1", 32)]
    [InlineData("192.0.0.0", 7)]
    public void Ip_outside_every_prefix_is_empty(string address, int length)
    {
        Assert.Empty(Load(BootstrapRegistryKind.IPv4, "bootstrap-ipv4.json").FindAddress(IPAddress.Parse(address), length));
    }

    [Fact]
    public void Invalid_prefixes_are_skipped()
    {
        var registry = Load(BootstrapRegistryKind.IPv4, "bootstrap-ipv4.json");
        Assert.Equal(4, registry.EntryCount);
        Assert.Equal("2026-12-01T00:00:00Z", registry.Publication);
    }

    [Theory]
    [InlineData(64496u, "https://rdap.example.net/asn-doc/")]
    [InlineData(64511u, "https://rdap.example.net/asn-doc/")]
    [InlineData(64512u, "https://rdap.example.net/asn-wide/")]
    [InlineData(65536u, "https://rdap.example.net/asn-single/")]
    [InlineData(131071u, "https://rdap.example.net/asn-wide/")]
    public void Asn_prefers_the_narrowest_range(uint asn, string expected)
    {
        Assert.Equal(expected, Load(BootstrapRegistryKind.Asn, "bootstrap-asn.json").FindAsn(asn)[0].AbsoluteUri);
    }

    [Theory]
    [InlineData(1u)]
    [InlineData(65000000u)]
    public void Asn_without_a_service_is_empty(uint asn)
    {
        Assert.Empty(Load(BootstrapRegistryKind.Asn, "bootstrap-asn.json").FindAsn(asn));
    }

    [Fact]
    public void Object_tags_read_the_three_element_format_case_insensitively()
    {
        var registry = Load(BootstrapRegistryKind.ObjectTags, "bootstrap-object-tags.json");
        Assert.Equal("https://rdap.example.net/tags/", registry.FindTag("example")[0].AbsoluteUri);
        Assert.Empty(registry.FindTag("hostmaster@example.net"));
        Assert.Empty(registry.FindTag("OTHER"));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{\"services\": {}}")]
    public void Invalid_files_throw(string json)
    {
        Assert.Throws<RdapBootstrapException>(() => BootstrapRegistry.Parse(BootstrapRegistryKind.Dns, json));
    }

    [Fact]
    public void File_names_follow_iana()
    {
        Assert.Equal("dns.json", BootstrapRegistry.FileName(BootstrapRegistryKind.Dns));
        Assert.Equal("ipv4.json", BootstrapRegistry.FileName(BootstrapRegistryKind.IPv4));
        Assert.Equal("ipv6.json", BootstrapRegistry.FileName(BootstrapRegistryKind.IPv6));
        Assert.Equal("asn.json", BootstrapRegistry.FileName(BootstrapRegistryKind.Asn));
        Assert.Equal("object-tags.json", BootstrapRegistry.FileName(BootstrapRegistryKind.ObjectTags));
    }
}
