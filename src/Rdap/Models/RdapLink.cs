using System.Text.Json.Serialization;

namespace Rdap.Models;

/// <summary>
/// A web link (RFC 9083, section 4.2, RFC 8288).
/// </summary>
public sealed class RdapLink
{
    /// <summary>The context URI.</summary>
    [JsonPropertyName("value")]
    public string? Value { get; init; }

    /// <summary>The relation type, e.g. <c>self</c>, <c>related</c> or <c>alternate</c>.</summary>
    [JsonPropertyName("rel")]
    public string? Rel { get; init; }

    /// <summary>The target URI.</summary>
    [JsonPropertyName("href")]
    public string? Href { get; init; }

    /// <summary>Title of the target.</summary>
    [JsonPropertyName("title")]
    public string? Title { get; init; }

    /// <summary>Media type of the target, e.g. <c>application/rdap+json</c>.</summary>
    [JsonPropertyName("type")]
    public string? Type { get; init; }
}
