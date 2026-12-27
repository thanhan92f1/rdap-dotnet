namespace Rdap.JCard;

/// <summary>
/// A telephone number from a jCard <c>tel</c> property.
/// </summary>
public sealed class VCardTelephone
{
    /// <summary>The number with any <c>tel:</c> URI prefix removed.</summary>
    public required string Number { get; init; }

    /// <summary>The <c>type</c> parameter values, e.g. <c>voice</c> or <c>fax</c>.</summary>
    public IReadOnlyList<string> Types { get; init; } = [];

    /// <summary>Whether the number is a fax number.</summary>
    public bool IsFax => Types.Contains("fax", StringComparer.OrdinalIgnoreCase);
}
