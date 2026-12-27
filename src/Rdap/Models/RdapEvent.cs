using System.Globalization;
using System.Text.Json.Serialization;

namespace Rdap.Models;

/// <summary>
/// A life-cycle event (RFC 9083, section 4.5).
/// </summary>
public sealed class RdapEvent
{
    private IReadOnlyList<RdapLink> _links = [];

    /// <summary>The event action, e.g. <c>registration</c>, <c>expiration</c>, <c>last changed</c>.</summary>
    [JsonPropertyName("eventAction")]
    public string? Action { get; init; }

    /// <summary>The handle of the entity responsible for the event, if given.</summary>
    [JsonPropertyName("eventActor")]
    public string? Actor { get; init; }

    /// <summary>The event date as sent by the server (RFC 3339 expected).</summary>
    [JsonPropertyName("eventDate")]
    public string? DateText { get; init; }

    /// <summary>Links related to the event.</summary>
    [JsonPropertyName("links")]
    public IReadOnlyList<RdapLink> Links { get => _links; init => _links = value ?? []; }

    /// <summary>
    /// <see cref="DateText"/> parsed as a timestamp (UTC assumed when no offset is given),
    /// or <see langword="null"/> when missing or unparsable.
    /// </summary>
    [JsonIgnore]
    public DateTimeOffset? Date =>
        DateTimeOffset.TryParse(
            DateText,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AllowWhiteSpaces,
            out var value)
            ? value
            : null;
}
