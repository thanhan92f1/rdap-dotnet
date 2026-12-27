using System.Text.Json.Serialization;

namespace Rdap.Models;

/// <summary>
/// A name server (RFC 9083, section 5.2).
/// </summary>
public sealed class RdapNameserver : RdapObject
{
    /// <summary>The host name in LDH (ASCII) form.</summary>
    [JsonPropertyName("ldhName")]
    public string? LdhName { get; init; }

    /// <summary>The host name in Unicode form, if provided.</summary>
    [JsonPropertyName("unicodeName")]
    public string? UnicodeName { get; init; }

    /// <summary>Glue addresses, if provided.</summary>
    [JsonPropertyName("ipAddresses")]
    public RdapIpAddresses? IpAddresses { get; init; }
}
