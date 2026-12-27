using System.Globalization;

namespace Rdap;

/// <summary>
/// Normalises domain names for queries: trims, drops the root dot, converts
/// IDNs to A-labels (punycode) and lower-cases.
/// </summary>
internal static class DomainName
{
    private static readonly IdnMapping Idn = new() { AllowUnassigned = true, UseStd3AsciiRules = false };

    public static string ToAscii(string name, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(name, parameterName);
        var trimmed = name.Trim();
        if (trimmed.EndsWith('.'))
        {
            trimmed = trimmed[..^1];
        }

        if (trimmed.Length == 0)
        {
            throw new ArgumentException("The domain name is empty.", parameterName);
        }

        string ascii;
        try
        {
            ascii = Idn.GetAscii(trimmed);
        }
        catch (ArgumentException ex)
        {
            throw new ArgumentException($"'{name}' is not a valid domain name: {ex.Message}", parameterName, ex);
        }

        ascii = ascii.ToLowerInvariant();
        if (ascii.Length > 253)
        {
            throw new ArgumentException($"'{name}' is longer than 253 characters.", parameterName);
        }

        foreach (var label in ascii.Split('.'))
        {
            if (label.Length is 0 or > 63)
            {
                throw new ArgumentException($"'{name}' has an empty label or one longer than 63 characters.", parameterName);
            }
        }

        foreach (var c in ascii)
        {
            if (!(char.IsAsciiLetterOrDigit(c) || c is '-' or '.' or '_'))
            {
                throw new ArgumentException($"'{name}' contains the character '{c}', which is not allowed in a domain name.", parameterName);
            }
        }

        return ascii;
    }
}
