using System.Text.Json;
using Rdap.Serialization;

namespace Rdap.Tests;

public sealed class ModelTests
{
    private static T Read<T>(string file, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> info) =>
        JsonSerializer.Deserialize(FakeServer.Fixture(file), info)!;

    [Fact]
    public void Domain()
    {
        var domain = Read("domain-example.com.json", RdapJsonContext.Default.RdapDomain);
        Assert.Equal("domain", domain.ObjectClassName);
        Assert.Equal("EXAMPLE.COM", domain.LdhName);
        Assert.Equal(3, domain.Status.Count);
        Assert.Equal(new[] { "NS1.EXAMPLE.NET", "NS2.EXAMPLE.NET" }, domain.Nameservers.Select(n => n.LdhName));
        Assert.Equal(new DateTimeOffset(1995, 8, 14, 4, 0, 0, TimeSpan.Zero), domain.FindEvent("REGISTRATION")!.Date);
        Assert.Equal(new DateTimeOffset(2030, 8, 13, 4, 0, 0, TimeSpan.Zero), domain.FindEvent("expiration")!.Date);
        Assert.Null(domain.FindEvent("last update of RDAP database")!.Date);
        Assert.Null(domain.FindEvent("transfer"));
        Assert.Equal(2, domain.Notices.Count);
        Assert.Equal(new Uri("https://www.example.net/terms"), new Uri(domain.Notices[0].Links[0].Href!));
        Assert.Equal("self", domain.Links[0].Rel);
        Assert.Contains("rdap_level_0", domain.RdapConformance);
        Assert.Null(domain.RawJson);
    }

    [Fact]
    public void Domain_secure_dns()
    {
        var secure = Read("domain-example.com.json", RdapJsonContext.Default.RdapDomain).SecureDns!;
        Assert.True(secure.DelegationSigned);
        Assert.Null(secure.ZoneSigned);
        var ds = Assert.Single(secure.DsData);
        Assert.Equal(370, ds.KeyTag);
        Assert.Equal(13, ds.Algorithm);
        Assert.Equal(2, ds.DigestType);
        Assert.Empty(secure.KeyData);
    }

    [Fact]
    public void Domain_registrar_and_nested_abuse_contact()
    {
        var domain = Read("domain-example.com.json", RdapJsonContext.Default.RdapDomain);
        var registrar = domain.Registrar!;
        Assert.Equal("Example Registrar, Inc.", registrar.Contact!.FullName);
        Assert.Equal("9999", registrar.FindPublicId("iana registrar id"));
        Assert.Null(registrar.FindPublicId("other"));

        var abuse = Assert.Single(domain.FindEntities("abuse"));
        Assert.Null(abuse.Contact!.FullName);
        Assert.Equal("abuse@example.net", Assert.Single(abuse.Contact.Emails));
        Assert.Equal("+1.5555550100", abuse.Contact.Telephones[0].Number);

        var registrant = Assert.Single(domain.FindEntities("registrant"));
        Assert.Equal("REDACTED FOR PRIVACY", registrant.Remarks[0].Title);
        Assert.Equal("VN", registrant.Contact!.Addresses[0].ToString());
    }

    [Fact]
    public void Ip_network()
    {
        var network = Read("ip-192.0.2.0.json", RdapJsonContext.Default.RdapIpNetwork);
        Assert.Equal("ip network", network.ObjectClassName);
        Assert.Equal("192.0.2.0", network.StartAddress);
        Assert.Equal("192.0.2.255", network.EndAddress);
        Assert.Equal("v4", network.IpVersion);
        Assert.Equal("TEST-NET-1", network.Name);
        Assert.Equal("ZZ", network.Country);
        Assert.Equal("NET-192-0-0-0-0", network.ParentHandle);
        Assert.Equal("192.0.2.0/24", Assert.Single(network.Cidrs).Notation);
        Assert.Equal("whois.example.net", network.Port43);
        Assert.Equal(new DateTimeOffset(2010, 1, 1, 5, 0, 0, TimeSpan.Zero), network.Events[0].Date);
        Assert.Equal("Documentation Network Operator", network.FindEntities("abuse")[0].Contact!.FullName);
    }

    [Fact]
    public void Autnum_reads_numbers_given_as_strings_and_null_arrays()
    {
        var autnum = Read("autnum-64496.json", RdapJsonContext.Default.RdapAutnum);
        Assert.Equal(64496, autnum.StartAutnum);
        Assert.Equal(64511, autnum.EndAutnum);
        Assert.Equal("AS-DOC", autnum.Name);
        Assert.Empty(autnum.Events);
        Assert.Empty(autnum.Notices);
        Assert.Equal("Documentation ASN Contact", autnum.FindEntities("TECHNICAL")[0].Contact!.FullName);
    }

    [Fact]
    public void Entity_and_nameserver()
    {
        var entity = Read("entity-EX1-EXAMPLE.json", RdapJsonContext.Default.RdapEntity);
        Assert.Equal("EX1-EXAMPLE", entity.Handle);
        Assert.Equal("EX1-EXAMPLE", entity.Events[0].Actor);
        Assert.Equal("C-1", entity.FindPublicId("Example Customer ID"));

        var nameserver = Read("nameserver-ns1.example.com.json", RdapJsonContext.Default.RdapNameserver);
        Assert.Equal("ns1.example.com", nameserver.LdhName);
        Assert.Equal("192.0.2.53", Assert.Single(nameserver.IpAddresses!.V4));
        Assert.Equal("2001:db8::53", Assert.Single(nameserver.IpAddresses.V6));
    }

    [Fact]
    public void Unknown_members_are_ignored()
    {
        var domain = JsonSerializer.Deserialize(
            "{\"objectClassName\":\"domain\",\"ldhName\":\"example.com\",\"x_custom\":{\"a\":[1,2]},\"status\":null}",
            RdapJsonContext.Default.RdapDomain)!;
        Assert.Equal("example.com", domain.LdhName);
        Assert.Empty(domain.Status);
        Assert.Empty(domain.Entities);
        Assert.Null(domain.Registrar);
    }

    [Fact]
    public void Nesting_depth_is_bounded()
    {
        var json = "{\"roles\":[\"abuse\"]}";
        for (var i = 0; i < 20; i++)
        {
            json = "{\"roles\":[\"abuse\"],\"entities\":[" + json + "]}";
        }

        var domain = JsonSerializer.Deserialize("{\"entities\":[" + json + "]}", RdapJsonContext.Default.RdapDomain)!;
        Assert.Equal(9, domain.FindEntities("abuse").Count);
    }
}
