namespace Rdap.Bootstrap;

/// <summary>
/// The IANA bootstrap registries (RFC 9224, RFC 8521).
/// </summary>
public enum BootstrapRegistryKind
{
    /// <summary>Domain names by top-level domain (<c>dns.json</c>).</summary>
    Dns = 0,

    /// <summary>IPv4 address space (<c>ipv4.json</c>).</summary>
    IPv4 = 1,

    /// <summary>IPv6 address space (<c>ipv6.json</c>).</summary>
    IPv6 = 2,

    /// <summary>Autonomous system numbers (<c>asn.json</c>).</summary>
    Asn = 3,

    /// <summary>Entity handle tags such as <c>-ARIN</c> (<c>object-tags.json</c>).</summary>
    ObjectTags = 4,
}
