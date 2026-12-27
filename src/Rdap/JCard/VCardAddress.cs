namespace Rdap.JCard;

/// <summary>
/// A postal address from a jCard <c>adr</c> property.
/// </summary>
public sealed class VCardAddress
{
    /// <summary>The formatted address from the <c>label</c> parameter, if any.</summary>
    public string? Label { get; init; }

    /// <summary>Post office box.</summary>
    public string? PostOfficeBox { get; init; }

    /// <summary>Extended address (apartment, suite).</summary>
    public string? ExtendedAddress { get; init; }

    /// <summary>Street address; multiple lines are joined with ", ".</summary>
    public string? Street { get; init; }

    /// <summary>City.</summary>
    public string? Locality { get; init; }

    /// <summary>Region, state or province.</summary>
    public string? Region { get; init; }

    /// <summary>Postal code.</summary>
    public string? PostalCode { get; init; }

    /// <summary>Country name.</summary>
    public string? Country { get; init; }

    /// <summary>ISO 3166 country code from the <c>cc</c> parameter (RFC 8605), if any.</summary>
    public string? CountryCode { get; init; }

    /// <summary>
    /// <see cref="Label"/> if present, otherwise the non-empty components joined with ", ".
    /// </summary>
    /// <returns>A single-line address.</returns>
    public override string ToString()
    {
        if (!string.IsNullOrWhiteSpace(Label))
        {
            return Label.ReplaceLineEndings(", ");
        }

        var parts = new[] { PostOfficeBox, ExtendedAddress, Street, Locality, Region, PostalCode, Country ?? CountryCode };
        return string.Join(", ", parts.Where(static p => !string.IsNullOrWhiteSpace(p)));
    }
}
