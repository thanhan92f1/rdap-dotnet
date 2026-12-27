namespace Rdap.JCard;

/// <summary>
/// The commonly used parts of a jCard (RFC 7095) contact.
/// </summary>
public sealed class VCard
{
    /// <summary>The <c>kind</c> property: <c>individual</c>, <c>org</c>, <c>group</c> or <c>location</c>.</summary>
    public string? Kind { get; init; }

    /// <summary>The formatted name (<c>fn</c>).</summary>
    public string? FullName { get; init; }

    /// <summary>The organisation name (first component of <c>org</c>).</summary>
    public string? Organization { get; init; }

    /// <summary>The job title (<c>title</c>).</summary>
    public string? Title { get; init; }

    /// <summary>The role (<c>role</c>).</summary>
    public string? Role { get; init; }

    /// <summary>E-mail addresses in document order.</summary>
    public IReadOnlyList<string> Emails { get; init; } = [];

    /// <summary>Telephone numbers in document order.</summary>
    public IReadOnlyList<VCardTelephone> Telephones { get; init; } = [];

    /// <summary>Postal addresses in document order.</summary>
    public IReadOnlyList<VCardAddress> Addresses { get; init; } = [];

    /// <summary>Every property of the card, including ones not mapped above.</summary>
    public IReadOnlyList<VCardProperty> Properties { get; init; } = [];
}
