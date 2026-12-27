using System.Text.Json.Serialization;

namespace Rdap.Models;

/// <summary>
/// IPv4 and IPv6 addresses of a name server.
/// </summary>
public sealed class RdapIpAddresses
{
    private IReadOnlyList<string> _v4 = [];
    private IReadOnlyList<string> _v6 = [];

    /// <summary>IPv4 addresses.</summary>
    [JsonPropertyName("v4")]
    public IReadOnlyList<string> V4 { get => _v4; init => _v4 = value ?? []; }

    /// <summary>IPv6 addresses.</summary>
    [JsonPropertyName("v6")]
    public IReadOnlyList<string> V6 { get => _v6; init => _v6 = value ?? []; }
}
