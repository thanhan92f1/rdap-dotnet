using System.Text.Json.Serialization;

namespace Rdap.Models;

/// <summary>
/// A notice or remark (RFC 9083, section 4.3).
/// </summary>
public sealed class RdapNotice
{
    private IReadOnlyList<string> _description = [];
    private IReadOnlyList<RdapLink> _links = [];

    /// <summary>The title.</summary>
    [JsonPropertyName("title")]
    public string? Title { get; init; }

    /// <summary>The type, e.g. <c>result set truncated due to authorization</c>.</summary>
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    /// <summary>Paragraphs of text.</summary>
    [JsonPropertyName("description")]
    public IReadOnlyList<string> Description { get => _description; init => _description = value ?? []; }

    /// <summary>Related links.</summary>
    [JsonPropertyName("links")]
    public IReadOnlyList<RdapLink> Links { get => _links; init => _links = value ?? []; }
}
