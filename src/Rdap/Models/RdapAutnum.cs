using System.Text.Json.Serialization;

namespace Rdap.Models;

/// <summary>
/// An autonomous system number registration (RFC 9083, section 5.5).
/// </summary>
public sealed class RdapAutnum : RdapObject
{
    /// <summary>First AS number of the block.</summary>
    [JsonPropertyName("startAutnum")]
    public long? StartAutnum { get; init; }

    /// <summary>Last AS number of the block.</summary>
    [JsonPropertyName("endAutnum")]
    public long? EndAutnum { get; init; }

    /// <summary>Registry-assigned name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>Registration type.</summary>
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    /// <summary>ISO 3166 country code.</summary>
    [JsonPropertyName("country")]
    public string? Country { get; init; }
}
