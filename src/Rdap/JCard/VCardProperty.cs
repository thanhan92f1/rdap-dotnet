namespace Rdap.JCard;

/// <summary>
/// One jCard property: name, parameters, value type and value(s) as text.
/// Structured values (such as <c>adr</c> or <c>n</c>) are flattened into
/// <see cref="Values"/> component by component.
/// </summary>
public sealed class VCardProperty
{
    /// <summary>The property name in lower case, e.g. <c>email</c>.</summary>
    public required string Name { get; init; }

    /// <summary>Parameters in lower case; multi-valued parameters are joined with commas.</summary>
    public IReadOnlyDictionary<string, string> Parameters { get; init; } = new Dictionary<string, string>();

    /// <summary>The value type, e.g. <c>text</c> or <c>uri</c>.</summary>
    public string? ValueType { get; init; }

    /// <summary>The value(s) as strings.</summary>
    public IReadOnlyList<string> Values { get; init; } = [];

    /// <summary>The value components joined by a space, or an empty string.</summary>
    public string Text => string.Join(' ', Values);
}
