using System.Text.Json.Serialization;

namespace Rdap.Models;

/// <summary>
/// A DS record.
/// </summary>
public sealed class RdapDsData
{
    /// <summary>The key tag.</summary>
    [JsonPropertyName("keyTag")]
    public int? KeyTag { get; init; }

    /// <summary>The DNSSEC algorithm number.</summary>
    [JsonPropertyName("algorithm")]
    public int? Algorithm { get; init; }

    /// <summary>The digest, hexadecimal.</summary>
    [JsonPropertyName("digest")]
    public string? Digest { get; init; }

    /// <summary>The digest type number.</summary>
    [JsonPropertyName("digestType")]
    public int? DigestType { get; init; }
}
