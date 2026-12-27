using System.Text.Json.Serialization;

namespace Rdap.Models;

/// <summary>
/// A public identifier (RFC 9083, section 4.8), e.g. an IANA Registrar ID.
/// </summary>
public sealed class RdapPublicId
{
    /// <summary>The identifier type, e.g. <c>IANA Registrar ID</c>.</summary>
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    /// <summary>The identifier.</summary>
    [JsonPropertyName("identifier")]
    public string? Identifier { get; init; }
}
