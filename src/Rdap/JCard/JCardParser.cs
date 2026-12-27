using System.Text.Json;

namespace Rdap.JCard;

/// <summary>
/// Lenient jCard (RFC 7095) reader. Malformed parts are skipped rather than
/// reported: registries differ widely in how they fill <c>vcardArray</c>.
/// </summary>
internal static class JCardParser
{
    private const int MaxProperties = 1000;

    public static VCard? Parse(JsonElement? vcardArray)
    {
        if (vcardArray is not { ValueKind: JsonValueKind.Array } root
            || root.GetArrayLength() < 2
            || root[0].ValueKind != JsonValueKind.String
            || !string.Equals(root[0].GetString(), "vcard", StringComparison.OrdinalIgnoreCase)
            || root[1].ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var properties = new List<VCardProperty>();
        var addresses = new List<VCardAddress>();
        var emails = new List<string>();
        var telephones = new List<VCardTelephone>();
        string? kind = null, fullName = null, organization = null, title = null, role = null;

        foreach (var item in root[1].EnumerateArray())
        {
            if (properties.Count >= MaxProperties)
            {
                break;
            }

            if (!TryReadProperty(item, out var property, out var structured))
            {
                continue;
            }

            properties.Add(property);
            var first = property.Values.Count > 0 ? property.Values[0] : null;
            switch (property.Name)
            {
                case "kind":
                    kind ??= first;
                    break;
                case "fn":
                    fullName ??= NullIfEmpty(property.Text);
                    break;
                case "org":
                    organization ??= NullIfEmpty(first);
                    break;
                case "title":
                    title ??= NullIfEmpty(property.Text);
                    break;
                case "role":
                    role ??= NullIfEmpty(property.Text);
                    break;
                case "email":
                    if (!string.IsNullOrWhiteSpace(first))
                    {
                        emails.Add(StripScheme(first, "mailto:"));
                    }

                    break;
                case "tel":
                    if (!string.IsNullOrWhiteSpace(first))
                    {
                        telephones.Add(new VCardTelephone
                        {
                            Number = StripScheme(first, "tel:"),
                            Types = SplitParameter(property, "type"),
                        });
                    }

                    break;
                case "adr":
                    addresses.Add(ReadAddress(property, structured));
                    break;
            }
        }

        return new VCard
        {
            Kind = kind,
            FullName = fullName,
            Organization = organization,
            Title = title,
            Role = role,
            Emails = emails,
            Telephones = telephones,
            Addresses = addresses,
            Properties = properties,
        };
    }

    private static bool TryReadProperty(JsonElement item, out VCardProperty property, out List<string?> structured)
    {
        property = null!;
        structured = [];
        if (item.ValueKind != JsonValueKind.Array || item.GetArrayLength() < 4 || item[0].ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var name = item[0].GetString()!.ToLowerInvariant();
        var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (item[1].ValueKind == JsonValueKind.Object)
        {
            foreach (var parameter in item[1].EnumerateObject())
            {
                var value = Flatten(parameter.Value);
                if (value.Count > 0)
                {
                    parameters[parameter.Name.ToLowerInvariant()] = string.Join(',', value);
                }
            }
        }

        var valueType = item[2].ValueKind == JsonValueKind.String ? item[2].GetString() : null;
        var values = new List<string>();
        for (var i = 3; i < item.GetArrayLength(); i++)
        {
            var value = item[i];
            if (i == 3 && value.ValueKind == JsonValueKind.Array)
            {
                // Structured value: keep positions (empty components stay empty).
                foreach (var component in value.EnumerateArray())
                {
                    var parts = Flatten(component);
                    structured.Add(parts.Count == 0 ? null : string.Join(", ", parts));
                }
            }

            values.AddRange(Flatten(value));
        }

        property = new VCardProperty
        {
            Name = name,
            Parameters = parameters,
            ValueType = valueType,
            Values = values,
        };
        return true;
    }

    private static List<string> Flatten(JsonElement value)
    {
        var result = new List<string>();
        Flatten(value, result, 0);
        return result;
    }

    private static void Flatten(JsonElement value, List<string> result, int depth)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                var text = value.GetString();
                if (!string.IsNullOrEmpty(text))
                {
                    result.Add(text);
                }

                break;
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
                result.Add(value.GetRawText());
                break;
            case JsonValueKind.Array when depth < 4:
                foreach (var element in value.EnumerateArray())
                {
                    Flatten(element, result, depth + 1);
                }

                break;
        }
    }

    private static VCardAddress ReadAddress(VCardProperty property, List<string?> structured)
    {
        string? At(int index) => index < structured.Count ? NullIfEmpty(structured[index]) : null;

        property.Parameters.TryGetValue("label", out var label);
        property.Parameters.TryGetValue("cc", out var countryCode);
        return new VCardAddress
        {
            Label = NullIfEmpty(label),
            PostOfficeBox = At(0),
            ExtendedAddress = At(1),
            Street = At(2),
            Locality = At(3),
            Region = At(4),
            PostalCode = At(5),
            Country = At(6),
            CountryCode = NullIfEmpty(countryCode),
        };
    }

    private static List<string> SplitParameter(VCardProperty property, string name)
    {
        if (!property.Parameters.TryGetValue(name, out var value))
        {
            return [];
        }

        return value
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(static v => v.ToLowerInvariant())
            .ToList();
    }

    private static string StripScheme(string value, string scheme)
    {
        var trimmed = value.Trim();
        return trimmed.StartsWith(scheme, StringComparison.OrdinalIgnoreCase) ? trimmed[scheme.Length..] : trimmed;
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
