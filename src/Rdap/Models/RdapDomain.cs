using System.Text.Json.Serialization;

namespace Rdap.Models;

/// <summary>
/// A domain name registration (RFC 9083, section 5.3).
/// </summary>
public sealed class RdapDomain : RdapObject
{
    private IReadOnlyList<RdapNameserver> _nameservers = [];
    private IReadOnlyList<RdapPublicId> _publicIds = [];

    /// <summary>The domain name in LDH (ASCII, A-label) form.</summary>
    [JsonPropertyName("ldhName")]
    public string? LdhName { get; init; }

    /// <summary>The domain name in Unicode (U-label) form, if the server provides it.</summary>
    [JsonPropertyName("unicodeName")]
    public string? UnicodeName { get; init; }

    /// <summary>Name servers of the domain.</summary>
    [JsonPropertyName("nameservers")]
    public IReadOnlyList<RdapNameserver> Nameservers { get => _nameservers; init => _nameservers = value ?? []; }

    /// <summary>DNSSEC delegation information.</summary>
    [JsonPropertyName("secureDNS")]
    public RdapSecureDns? SecureDns { get; init; }

    /// <summary>Public identifiers.</summary>
    [JsonPropertyName("publicIds")]
    public IReadOnlyList<RdapPublicId> PublicIds { get => _publicIds; init => _publicIds = value ?? []; }

    /// <summary>The IP network the domain is part of (reverse DNS domains).</summary>
    [JsonPropertyName("network")]
    public RdapIpNetwork? Network { get; init; }

    /// <summary>The first entity with the <c>registrar</c> role, or <see langword="null"/>.</summary>
    [JsonIgnore]
    public RdapEntity? Registrar
    {
        get
        {
            var registrars = FindEntities("registrar");
            return registrars.Count > 0 ? registrars[0] : null;
        }
    }
}
