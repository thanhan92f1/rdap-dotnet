using System.Globalization;
using System.Net;
using System.Text.Json;

namespace Rdap.Bootstrap;

/// <summary>
/// A parsed IANA bootstrap file with longest-match lookup (RFC 9224, section 5).
/// </summary>
internal sealed class BootstrapRegistry
{
    private readonly Dictionary<string, IReadOnlyList<Uri>> _labels = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(IpPrefix Prefix, IReadOnlyList<Uri> Urls)> _prefixes = [];
    private readonly List<(uint Start, uint End, IReadOnlyList<Uri> Urls)> _ranges = [];

    private BootstrapRegistry(BootstrapRegistryKind kind, string? publication)
    {
        Kind = kind;
        Publication = publication;
    }

    public BootstrapRegistryKind Kind { get; }

    public string? Publication { get; }

    public int EntryCount => _labels.Count + _prefixes.Count + _ranges.Count;

    public static string FileName(BootstrapRegistryKind kind) => kind switch
    {
        BootstrapRegistryKind.Dns => "dns.json",
        BootstrapRegistryKind.IPv4 => "ipv4.json",
        BootstrapRegistryKind.IPv6 => "ipv6.json",
        BootstrapRegistryKind.Asn => "asn.json",
        BootstrapRegistryKind.ObjectTags => "object-tags.json",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <exception cref="RdapBootstrapException">The document is not a valid bootstrap file.</exception>
    public static BootstrapRegistry Parse(BootstrapRegistryKind kind, string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("services", out var services)
                || services.ValueKind != JsonValueKind.Array)
            {
                throw new RdapBootstrapException($"The {FileName(kind)} bootstrap file has no \"services\" array.");
            }

            var publication = root.TryGetProperty("publication", out var p) && p.ValueKind == JsonValueKind.String
                ? p.GetString()
                : null;
            var registry = new BootstrapRegistry(kind, publication);
            foreach (var service in services.EnumerateArray())
            {
                // [entries, urls] or, for object tags, [contacts, entries, urls].
                if (service.ValueKind != JsonValueKind.Array || service.GetArrayLength() < 2)
                {
                    continue;
                }

                var count = service.GetArrayLength();
                var urls = ReadUrls(service[count - 1]);
                if (urls.Count == 0 || service[count - 2].ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var entry in service[count - 2].EnumerateArray())
                {
                    if (entry.ValueKind == JsonValueKind.String)
                    {
                        registry.Add(entry.GetString()!, urls);
                    }
                }
            }

            return registry;
        }
        catch (JsonException ex)
        {
            throw new RdapBootstrapException($"The {FileName(kind)} bootstrap file is not valid JSON.", ex);
        }
    }

    /// <summary>Servers for a domain name in ASCII form, by longest matching label suffix.</summary>
    public IReadOnlyList<Uri> FindDomain(string asciiName)
    {
        var name = asciiName.TrimEnd('.');
        while (name.Length > 0)
        {
            if (_labels.TryGetValue(name, out var urls))
            {
                return urls;
            }

            var dot = name.IndexOf('.', StringComparison.Ordinal);
            if (dot < 0)
            {
                break;
            }

            name = name[(dot + 1)..];
        }

        return _labels.TryGetValue(string.Empty, out var root) ? root : [];
    }

    /// <summary>Servers for an address or prefix, by longest matching prefix.</summary>
    public IReadOnlyList<Uri> FindAddress(IPAddress address, int prefixLength)
    {
        var query = IpPrefix.FromAddress(address, prefixLength);
        IReadOnlyList<Uri> best = [];
        var bestLength = -1;
        foreach (var (prefix, urls) in _prefixes)
        {
            if (prefix.Length > bestLength && prefix.Contains(query))
            {
                best = urls;
                bestLength = prefix.Length;
            }
        }

        return best;
    }

    /// <summary>Servers for an AS number, preferring the narrowest matching range.</summary>
    public IReadOnlyList<Uri> FindAsn(uint asn)
    {
        IReadOnlyList<Uri> best = [];
        var bestSpan = ulong.MaxValue;
        foreach (var (start, end, urls) in _ranges)
        {
            var span = (ulong)end - start;
            if (asn >= start && asn <= end && span < bestSpan)
            {
                best = urls;
                bestSpan = span;
            }
        }

        return best;
    }

    /// <summary>Servers for an object tag such as <c>ARIN</c> (case-insensitive).</summary>
    public IReadOnlyList<Uri> FindTag(string tag) => _labels.TryGetValue(tag, out var urls) ? urls : [];

    private void Add(string entry, IReadOnlyList<Uri> urls)
    {
        var value = entry.Trim();
        switch (Kind)
        {
            case BootstrapRegistryKind.Dns:
                _labels.TryAdd(value.TrimEnd('.').ToLowerInvariant(), urls);
                break;
            case BootstrapRegistryKind.ObjectTags:
                _labels.TryAdd(value, urls);
                break;
            case BootstrapRegistryKind.IPv4:
            case BootstrapRegistryKind.IPv6:
                if (IpPrefix.TryParse(value, out var prefix))
                {
                    _prefixes.Add((prefix, urls));
                }

                break;
            case BootstrapRegistryKind.Asn:
                if (TryParseRange(value, out var start, out var end))
                {
                    _ranges.Add((start, end, urls));
                }

                break;
        }
    }

    private static bool TryParseRange(string value, out uint start, out uint end)
    {
        var dash = value.IndexOf('-', StringComparison.Ordinal);
        if (dash < 0)
        {
            var ok = uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out start);
            end = start;
            return ok;
        }

        end = 0;
        return uint.TryParse(value.AsSpan(0, dash), NumberStyles.None, CultureInfo.InvariantCulture, out start)
            && uint.TryParse(value.AsSpan(dash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out end)
            && start <= end;
    }

    private static List<Uri> ReadUrls(JsonElement array)
    {
        var secure = new List<Uri>();
        var plain = new List<Uri>();
        if (array.ValueKind != JsonValueKind.Array)
        {
            return secure;
        }

        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var text = item.GetString()!.Trim();
            if (!text.EndsWith('/'))
            {
                text += "/";
            }

            if (!Uri.TryCreate(text, UriKind.Absolute, out var uri))
            {
                continue;
            }

            if (uri.Scheme == Uri.UriSchemeHttps)
            {
                secure.Add(uri);
            }
            else if (uri.Scheme == Uri.UriSchemeHttp)
            {
                plain.Add(uri);
            }
        }

        // RFC 9224, section 3: prefer HTTPS when both are offered.
        secure.AddRange(plain);
        return secure;
    }
}
