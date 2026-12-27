using System.Text.Json.Serialization;

namespace Rdap.Models;

/// <summary>
/// A DNSKEY record.
/// </summary>
public sealed class RdapKeyData
{
    /// <summary>The flags field.</summary>
    [JsonPropertyName("flags")]
    public int? Flags { get; init; }

    /// <summary>The protocol field.</summary>
    [JsonPropertyName("protocol")]
    public int? Protocol { get; init; }

    /// <summary>The public key, Base64.</summary>
    [JsonPropertyName("publicKey")]
    public string? PublicKey { get; init; }

    /// <summary>The DNSSEC algorithm number.</summary>
    [JsonPropertyName("algorithm")]
    public int? Algorithm { get; init; }
}
