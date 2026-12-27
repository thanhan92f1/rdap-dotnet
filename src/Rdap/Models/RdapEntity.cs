using System.Text.Json;
using System.Text.Json.Serialization;
using Rdap.JCard;

namespace Rdap.Models;

/// <summary>
/// An entity: a person or organisation such as a registrar, registrant or
/// abuse contact (RFC 9083, section 5.1).
/// </summary>
public sealed class RdapEntity : RdapObject
{
    private IReadOnlyList<string> _roles = [];
    private IReadOnlyList<RdapPublicId> _publicIds = [];
    private IReadOnlyList<RdapEvent> _asEventActor = [];
    private IReadOnlyList<RdapIpNetwork> _networks = [];
    private IReadOnlyList<RdapAutnum> _autnums = [];
    private VCard? _contact;
    private bool _contactParsed;

    /// <summary>Roles of the entity relative to the containing object.</summary>
    [JsonPropertyName("roles")]
    public IReadOnlyList<string> Roles { get => _roles; init => _roles = value ?? []; }

    /// <summary>Contact information as a jCard (RFC 7095) array; see <see cref="Contact"/>.</summary>
    [JsonPropertyName("vcardArray")]
    public JsonElement? VCardArray { get; init; }

    /// <summary>Public identifiers, e.g. the IANA Registrar ID.</summary>
    [JsonPropertyName("publicIds")]
    public IReadOnlyList<RdapPublicId> PublicIds { get => _publicIds; init => _publicIds = value ?? []; }

    /// <summary>Events in which this entity acted.</summary>
    [JsonPropertyName("asEventActor")]
    public IReadOnlyList<RdapEvent> AsEventActor { get => _asEventActor; init => _asEventActor = value ?? []; }

    /// <summary>IP networks registered to this entity, when the server includes them.</summary>
    [JsonPropertyName("networks")]
    public IReadOnlyList<RdapIpNetwork> Networks { get => _networks; init => _networks = value ?? []; }

    /// <summary>Autonomous system numbers registered to this entity, when the server includes them.</summary>
    [JsonPropertyName("autnums")]
    public IReadOnlyList<RdapAutnum> Autnums { get => _autnums; init => _autnums = value ?? []; }

    /// <summary>
    /// The parsed jCard, or <see langword="null"/> when the entity has no
    /// (well-formed) <c>vcardArray</c>. Redacted contacts often have none.
    /// </summary>
    [JsonIgnore]
    public VCard? Contact
    {
        get
        {
            if (!_contactParsed)
            {
                _contact = JCardParser.Parse(VCardArray);
                _contactParsed = true;
            }

            return _contact;
        }
    }

    /// <summary>
    /// The identifier of the first public ID whose type matches (case-insensitive),
    /// e.g. <c>IANA Registrar ID</c>.
    /// </summary>
    /// <param name="type">The public ID type.</param>
    /// <returns>The identifier or <see langword="null"/>.</returns>
    public string? FindPublicId(string type)
    {
        foreach (var id in PublicIds)
        {
            if (string.Equals(id.Type, type, StringComparison.OrdinalIgnoreCase))
            {
                return id.Identifier;
            }
        }

        return null;
    }
}
