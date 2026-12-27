using System.Text.Json.Serialization;

namespace Rdap.Models;

/// <summary>
/// A CIDR block from the <c>cidr0</c> extension.
/// </summary>
public sealed class RdapCidr
{
    /// <summary>IPv4 prefix, if this is an IPv4 block.</summary>
    [JsonPropertyName("v4prefix")]
    public string? V4Prefix { get; init; }

    /// <summary>IPv6 prefix, if this is an IPv6 block.</summary>
    [JsonPropertyName("v6prefix")]
    public string? V6Prefix { get; init; }

    /// <summary>Prefix length.</summary>
    [JsonPropertyName("length")]
    public int? Length { get; init; }

    /// <summary>The block in <c>prefix/length</c> notation, or <see langword="null"/> if incomplete.</summary>
    [JsonIgnore]
    public string? Notation
    {
        get
        {
            var prefix = V4Prefix ?? V6Prefix;
            return prefix is null || Length is null
                ? null
                : prefix + "/" + Length.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
