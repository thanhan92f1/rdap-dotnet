using System.Text.Json.Serialization;

namespace Rdap.Models;

/// <summary>
/// An RDAP error response body (RFC 9083, section 6).
/// </summary>
internal sealed class RdapErrorResponse
{
    [JsonPropertyName("errorCode")]
    public int? ErrorCode { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }

    [JsonPropertyName("description")]
    public IReadOnlyList<string>? Description { get; init; }
}
