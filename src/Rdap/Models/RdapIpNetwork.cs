using System.Text.Json.Serialization;

namespace Rdap.Models;

/// <summary>
/// An IP network registration (RFC 9083, section 5.4).
/// </summary>
public sealed class RdapIpNetwork : RdapObject
{
    private IReadOnlyList<RdapCidr> _cidrs = [];

    /// <summary>First address of the network.</summary>
    [JsonPropertyName("startAddress")]
    public string? StartAddress { get; init; }

    /// <summary>Last address of the network.</summary>
    [JsonPropertyName("endAddress")]
    public string? EndAddress { get; init; }

    /// <summary><c>v4</c> or <c>v6</c>.</summary>
    [JsonPropertyName("ipVersion")]
    public string? IpVersion { get; init; }

    /// <summary>Registry-assigned network name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>Allocation type, e.g. <c>ALLOCATED PA</c> or <c>DIRECT ALLOCATION</c>.</summary>
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    /// <summary>ISO 3166 country code.</summary>
    [JsonPropertyName("country")]
    public string? Country { get; init; }

    /// <summary>Handle of the parent network.</summary>
    [JsonPropertyName("parentHandle")]
    public string? ParentHandle { get; init; }

    /// <summary>CIDR blocks of the network (the widely deployed <c>cidr0</c> extension).</summary>
    [JsonPropertyName("cidr0_cidrs")]
    public IReadOnlyList<RdapCidr> Cidrs { get => _cidrs; init => _cidrs = value ?? []; }
}
