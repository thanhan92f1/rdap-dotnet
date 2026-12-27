using System.Text.Json.Serialization;

namespace Rdap.Models;

/// <summary>
/// Members shared by every RDAP object class (RFC 9083, section 4 and 5).
/// </summary>
public abstract class RdapObject
{
    private IReadOnlyList<string> _rdapConformance = [];
    private IReadOnlyList<RdapNotice> _notices = [];
    private IReadOnlyList<string> _status = [];
    private IReadOnlyList<RdapEvent> _events = [];
    private IReadOnlyList<RdapLink> _links = [];
    private IReadOnlyList<RdapNotice> _remarks = [];
    private IReadOnlyList<RdapEntity> _entities = [];

    /// <summary>The object class, e.g. <c>domain</c>, <c>entity</c> or <c>ip network</c>.</summary>
    [JsonPropertyName("objectClassName")]
    public string? ObjectClassName { get; init; }

    /// <summary>Registry-unique identifier of the object.</summary>
    [JsonPropertyName("handle")]
    public string? Handle { get; init; }

    /// <summary>Specifications the server claims to follow (top-level responses only).</summary>
    [JsonPropertyName("rdapConformance")]
    public IReadOnlyList<string> RdapConformance { get => _rdapConformance; init => _rdapConformance = value ?? []; }

    /// <summary>Notices about the service (top-level responses only), such as terms of use.</summary>
    [JsonPropertyName("notices")]
    public IReadOnlyList<RdapNotice> Notices { get => _notices; init => _notices = value ?? []; }

    /// <summary>Status values (RFC 9083, section 4.6), e.g. <c>active</c> or <c>client transfer prohibited</c>.</summary>
    [JsonPropertyName("status")]
    public IReadOnlyList<string> Status { get => _status; init => _status = value ?? []; }

    /// <summary>Life-cycle events such as registration, expiration and last changed.</summary>
    [JsonPropertyName("events")]
    public IReadOnlyList<RdapEvent> Events { get => _events; init => _events = value ?? []; }

    /// <summary>Links to related resources.</summary>
    [JsonPropertyName("links")]
    public IReadOnlyList<RdapLink> Links { get => _links; init => _links = value ?? []; }

    /// <summary>Remarks about this object.</summary>
    [JsonPropertyName("remarks")]
    public IReadOnlyList<RdapNotice> Remarks { get => _remarks; init => _remarks = value ?? []; }

    /// <summary>Related entities (registrar, registrant, abuse contact, ...).</summary>
    [JsonPropertyName("entities")]
    public IReadOnlyList<RdapEntity> Entities { get => _entities; init => _entities = value ?? []; }

    /// <summary>Host name of the legacy WHOIS (port 43) service for this object.</summary>
    [JsonPropertyName("port43")]
    public string? Port43 { get; init; }

    /// <summary>Language of the textual content (BCP 47 tag).</summary>
    [JsonPropertyName("lang")]
    public string? Lang { get; init; }

    /// <summary>The JSON document exactly as returned by the server (top-level responses only).</summary>
    [JsonIgnore]
    public string? RawJson { get; internal set; }

    /// <summary>The URL that finally answered the query, after redirects (top-level responses only).</summary>
    [JsonIgnore]
    public Uri? SourceUri { get; internal set; }

    /// <summary>
    /// The first event with the given action (case-insensitive), e.g. <c>registration</c>,
    /// <c>expiration</c> or <c>last changed</c>; <see langword="null"/> if there is none.
    /// </summary>
    /// <param name="action">The event action.</param>
    /// <returns>The event or <see langword="null"/>.</returns>
    public RdapEvent? FindEvent(string action)
    {
        foreach (var item in Events)
        {
            if (string.Equals(item.Action, action, StringComparison.OrdinalIgnoreCase))
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>
    /// Entities with the given role (case-insensitive), searching nested entities too,
    /// e.g. the abuse contact that is usually nested inside the registrar.
    /// </summary>
    /// <param name="role">The role, e.g. <c>registrar</c>, <c>registrant</c> or <c>abuse</c>.</param>
    /// <returns>Matching entities in document order.</returns>
    public IReadOnlyList<RdapEntity> FindEntities(string role)
    {
        var result = new List<RdapEntity>();
        Collect(Entities, role, result, 0);
        return result;
    }

    private static void Collect(IReadOnlyList<RdapEntity> entities, string role, List<RdapEntity> result, int depth)
    {
        // Guard against pathological nesting in hostile responses.
        if (depth > 8)
        {
            return;
        }

        foreach (var entity in entities)
        {
            foreach (var candidate in entity.Roles)
            {
                if (string.Equals(candidate, role, StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(entity);
                    break;
                }
            }

            Collect(entity.Entities, role, result, depth + 1);
        }
    }
}
