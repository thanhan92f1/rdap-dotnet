using System.Text.Json.Serialization;

namespace Rdap.Models;

/// <summary>
/// DNSSEC information of a domain (RFC 9083, section 5.3).
/// </summary>
public sealed class RdapSecureDns
{
    private IReadOnlyList<RdapDsData> _dsData = [];
    private IReadOnlyList<RdapKeyData> _keyData = [];

    /// <summary>Whether the zone is signed.</summary>
    [JsonPropertyName("zoneSigned")]
    public bool? ZoneSigned { get; init; }

    /// <summary>Whether the delegation is signed (a DS record exists in the parent).</summary>
    [JsonPropertyName("delegationSigned")]
    public bool? DelegationSigned { get; init; }

    /// <summary>Maximum signature lifetime in seconds.</summary>
    [JsonPropertyName("maxSigLife")]
    public long? MaxSigLife { get; init; }

    /// <summary>DS records.</summary>
    [JsonPropertyName("dsData")]
    public IReadOnlyList<RdapDsData> DsData { get => _dsData; init => _dsData = value ?? []; }

    /// <summary>DNSKEY records.</summary>
    [JsonPropertyName("keyData")]
    public IReadOnlyList<RdapKeyData> KeyData { get => _keyData; init => _keyData = value ?? []; }
}
