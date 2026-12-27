using System.Net;
using Rdap.Bootstrap;

namespace Rdap.Tests;

public sealed class IpPrefixTests
{
    [Theory]
    [InlineData("192.0.2.77/24", "192.0.2.0/24")]
    [InlineData("192.0.2.1", "192.0.2.1/32")]
    [InlineData("198.51.100.255/23", "198.51.100.0/23")]
    [InlineData("2001:db8:abcd::1/33", "2001:db8:8000::/33")]
    [InlineData("0.0.0.0/0", "0.0.0.0/0")]
    public void Parses_and_masks(string text, string expected)
    {
        Assert.True(IpPrefix.TryParse(text, out var prefix));
        Assert.Equal(expected, prefix.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("192.0.2.0/")]
    [InlineData("192.0.2.0/33")]
    [InlineData("192.0.2.0/-1")]
    [InlineData("2001:db8::/129")]
    [InlineData("example.com/24")]
    public void Rejects_invalid_prefixes(string? text)
    {
        Assert.False(IpPrefix.TryParse(text, out _));
    }

    [Fact]
    public void Containment()
    {
        Assert.True(IpPrefix.TryParse("192.0.2.0/24", out var net));
        Assert.True(net.Contains(IpPrefix.FromAddress(IPAddress.Parse("192.0.2.200"), 32)));
        Assert.True(net.Contains(IpPrefix.FromAddress(IPAddress.Parse("192.0.2.128"), 25)));
        Assert.False(net.Contains(IpPrefix.FromAddress(IPAddress.Parse("192.0.2.0"), 23)));
        Assert.False(net.Contains(IpPrefix.FromAddress(IPAddress.Parse("192.0.3.0"), 32)));
        Assert.False(net.Contains(IpPrefix.FromAddress(IPAddress.Parse("2001:db8::"), 128)));
        Assert.False(net.Contains(default));
        Assert.Equal(32, net.AddressBits);
    }

    [Fact]
    public void FromAddress_rejects_long_prefixes()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => IpPrefix.FromAddress(IPAddress.Parse("192.0.2.1"), 33));
    }
}
