using System.Globalization;
using System.Text;
using Rdap.Models;

namespace Rdap.Cli;

/// <summary>Human-readable summaries of RDAP objects.</summary>
internal static class TextOutput
{
    private const int LabelWidth = 14;
    private const int MaxContactDepth = 4;
    private const string NotDisclosed = "(not disclosed)";

    public static string Format(RdapObject result)
    {
        var output = new StringBuilder();
        switch (result)
        {
            case RdapDomain domain:
                FormatDomain(output, domain);
                break;
            case RdapNameserver nameserver:
                FormatNameserver(output, nameserver);
                break;
            case RdapIpNetwork network:
                FormatNetwork(output, network);
                break;
            case RdapAutnum autnum:
                FormatAutnum(output, autnum);
                break;
            case RdapEntity entity:
                FormatEntity(output, entity);
                break;
        }

        Field(output, "Server", result.SourceUri?.AbsoluteUri);
        return output.ToString().TrimEnd();
    }

    private static void FormatDomain(StringBuilder output, RdapDomain domain)
    {
        var name = domain.LdhName?.ToLowerInvariant();
        if (domain.UnicodeName is { Length: > 0 } unicode && !string.Equals(unicode, name, StringComparison.OrdinalIgnoreCase))
        {
            name += " (" + unicode + ")";
        }

        Field(output, "Domain", name);
        Field(output, "Handle", domain.Handle);
        Common(output, domain);
        Field(output, "Nameservers", string.Join(", ", domain.Nameservers.Select(n => n.LdhName?.ToLowerInvariant()).Where(n => n is not null)));
        if (domain.SecureDns is { } secure)
        {
            Field(output, "DNSSEC", secure.DelegationSigned switch
            {
                true => "signed",
                false => "unsigned",
                null => null,
            });
        }

        if (domain.Registrar is { } registrar)
        {
            var ianaId = registrar.FindPublicId("IANA Registrar ID");
            Field(output, "Registrar", (DisplayName(registrar) ?? NotDisclosed) + (ianaId is null ? string.Empty : $" (IANA ID {ianaId})"));
        }

        Contacts(output, domain, skipRegistrar: true);
    }

    private static void FormatNameserver(StringBuilder output, RdapNameserver nameserver)
    {
        Field(output, "Nameserver", nameserver.LdhName?.ToLowerInvariant());
        Field(output, "Handle", nameserver.Handle);
        Field(output, "IPv4", string.Join(", ", nameserver.IpAddresses?.V4 ?? []));
        Field(output, "IPv6", string.Join(", ", nameserver.IpAddresses?.V6 ?? []));
        Common(output, nameserver);
        Contacts(output, nameserver, skipRegistrar: false);
    }

    private static void FormatNetwork(StringBuilder output, RdapIpNetwork network)
    {
        Field(output, "Network", network.Name);
        Field(output, "Handle", network.Handle);
        if (network.StartAddress is not null || network.EndAddress is not null)
        {
            Field(output, "Range", $"{network.StartAddress} - {network.EndAddress}");
        }

        Field(output, "CIDR", string.Join(", ", network.Cidrs.Select(c => c.Notation).Where(c => c is not null)));
        Field(output, "Type", network.Type);
        Field(output, "Country", network.Country);
        Field(output, "Parent", network.ParentHandle);
        Common(output, network);
        Contacts(output, network, skipRegistrar: false);
    }

    private static void FormatAutnum(StringBuilder output, RdapAutnum autnum)
    {
        var range = autnum.StartAutnum is { } start
            ? autnum.EndAutnum is { } end && end != start
                ? string.Create(CultureInfo.InvariantCulture, $"AS{start} - AS{end}")
                : string.Create(CultureInfo.InvariantCulture, $"AS{start}")
            : null;
        Field(output, "AS number", range);
        Field(output, "Name", autnum.Name);
        Field(output, "Handle", autnum.Handle);
        Field(output, "Type", autnum.Type);
        Field(output, "Country", autnum.Country);
        Common(output, autnum);
        Contacts(output, autnum, skipRegistrar: false);
    }

    private static void FormatEntity(StringBuilder output, RdapEntity entity)
    {
        Field(output, "Entity", entity.Handle);
        Field(output, "Roles", string.Join(", ", entity.Roles));
        if (entity.Contact is { } card)
        {
            Field(output, "Name", card.FullName);
            Field(output, "Organization", card.Organization);
            Field(output, "Kind", card.Kind);
            Field(output, "Email", string.Join(", ", card.Emails));
            Field(output, "Phone", string.Join(", ", card.Telephones.Select(t => t.IsFax ? t.Number + " (fax)" : t.Number)));
            foreach (var address in card.Addresses)
            {
                Field(output, "Address", address.ToString());
            }
        }

        Common(output, entity);
        Contacts(output, entity, skipRegistrar: false);
    }

    private static void Common(StringBuilder output, RdapObject result)
    {
        Field(output, "Status", string.Join(", ", result.Status));
        foreach (var item in result.Events)
        {
            if (item.Action is null)
            {
                continue;
            }

            var when = item.Date is { } date
                ? date.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss'Z'", CultureInfo.InvariantCulture)
                : item.DateText;
            Field(output, Capitalize(item.Action), when);
        }

        Field(output, "WHOIS", result.Port43);
    }

    private static void Contacts(StringBuilder output, RdapObject result, bool skipRegistrar)
    {
        var seen = new HashSet<RdapEntity>(ReferenceEqualityComparer.Instance);
        Walk(result.Entities, 0);

        void Walk(IReadOnlyList<RdapEntity> entities, int depth)
        {
            if (depth >= MaxContactDepth)
            {
                return;
            }

            foreach (var entity in entities)
            {
                if (!seen.Add(entity))
                {
                    continue;
                }

                var isRegistrar = entity.Roles.Contains("registrar", StringComparer.OrdinalIgnoreCase);
                if (!(skipRegistrar && isRegistrar && depth == 0))
                {
                    var roles = entity.Roles.Count == 0 ? "Contact" : string.Join(", ", entity.Roles.Select(Capitalize));
                    Field(output, roles, ContactLine(entity));
                }

                Walk(entity.Entities, depth + 1);
            }
        }
    }

    private static string ContactLine(RdapEntity entity)
    {
        var card = entity.Contact;
        var parts = new List<string>();
        if (DisplayName(entity) is { } name)
        {
            parts.Add(name);
        }

        if (card?.Organization is { } organization && !parts.Contains(organization, StringComparer.Ordinal))
        {
            parts.Add(organization);
        }

        if (card is not null && card.Emails.Count > 0)
        {
            parts.Add("<" + card.Emails[0] + ">");
        }

        if (card is not null && card.Telephones.Count > 0)
        {
            parts.Add(card.Telephones[0].Number);
        }

        return parts.Count == 0 ? NotDisclosed : string.Join(" ", parts);
    }

    private static string? DisplayName(RdapEntity entity) =>
        entity.Contact?.FullName ?? entity.Contact?.Organization ?? entity.Handle;

    private static string Capitalize(string text) =>
        text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static void Field(StringBuilder output, string label, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        var padded = label.Length + 1 >= LabelWidth ? label + ": " : (label + ":").PadRight(LabelWidth);
        output.Append(padded).AppendLine(value);
    }
}
