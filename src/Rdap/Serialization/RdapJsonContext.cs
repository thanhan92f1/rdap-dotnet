using System.Text.Json.Serialization;
using Rdap.Bootstrap;
using Rdap.Models;

namespace Rdap.Serialization;

/// <summary>
/// Source-generated serializers: no reflection, so the library works with
/// trimming and Native AOT.
/// </summary>
[JsonSourceGenerationOptions(
    NumberHandling = JsonNumberHandling.AllowReadingFromString,
    ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(RdapDomain))]
[JsonSerializable(typeof(RdapNameserver))]
[JsonSerializable(typeof(RdapEntity))]
[JsonSerializable(typeof(RdapIpNetwork))]
[JsonSerializable(typeof(RdapAutnum))]
[JsonSerializable(typeof(RdapErrorResponse))]
[JsonSerializable(typeof(BootstrapCacheEntry))]
internal sealed partial class RdapJsonContext : JsonSerializerContext
{
}
