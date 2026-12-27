using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace Rdap.Cli;

internal enum QueryKind
{
    Domain,
    Nameserver,
    Ip,
    Asn,
    Entity,
}

internal enum CliAction
{
    Query,
    Help,
    Version,
}

/// <summary>Parsed command line.</summary>
internal sealed partial class Arguments
{
    public CliAction Action { get; private init; }

    public QueryKind Kind { get; private init; }

    public string Query { get; private init; } = string.Empty;

    public bool Json { get; private init; }

    public bool NoCache { get; private init; }

    public Uri? Server { get; private init; }

    public Uri? Bootstrap { get; private init; }

    public TimeSpan? Timeout { get; private init; }

    /// <summary>Parses <paramref name="args"/>.</summary>
    /// <exception cref="UsageException">The arguments are invalid.</exception>
    public static Arguments Parse(IReadOnlyList<string> args)
    {
        var positional = new List<string>();
        bool json = false, noCache = false;
        Uri? server = null, bootstrap = null;
        TimeSpan? timeout = null;

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (positional.Count > 0 && arg == "--")
            {
                positional.AddRange(args.Skip(i + 1));
                break;
            }

            if (!arg.StartsWith('-') || arg == "-")
            {
                positional.Add(arg);
                continue;
            }

            var (name, inline) = SplitOption(arg);
            switch (name)
            {
                case "-h":
                case "--help":
                    return new Arguments { Action = CliAction.Help };
                case "-V":
                case "--version":
                    return new Arguments { Action = CliAction.Version };
                case "-j":
                case "--json":
                    json = true;
                    break;
                case "--no-cache":
                    noCache = true;
                    break;
                case "-s":
                case "--server":
                    server = ParseUri(name, Value(args, ref i, name, inline));
                    break;
                case "--bootstrap":
                    bootstrap = ParseUri(name, Value(args, ref i, name, inline));
                    break;
                case "-t":
                case "--timeout":
                    var text = Value(args, ref i, name, inline);
                    if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
                        || seconds <= 0
                        || seconds > 3600)
                    {
                        throw new UsageException($"--timeout expects a number of seconds between 0 and 3600, got '{text}'.");
                    }

                    timeout = TimeSpan.FromSeconds(seconds);
                    break;
                default:
                    throw new UsageException($"Unknown option '{arg}'.");
            }
        }

        if (positional.Count == 0)
        {
            return new Arguments { Action = CliAction.Help };
        }

        QueryKind kind;
        string query;
        if (positional.Count == 1)
        {
            query = positional[0];
            kind = Guess(query);
        }
        else if (positional.Count == 2)
        {
            kind = ParseKind(positional[0]);
            query = positional[1];
        }
        else
        {
            throw new UsageException("Expected one query, e.g. 'rdap domain example.com'.");
        }

        query = query.Trim();
        if (query.Length == 0)
        {
            throw new UsageException("The query is empty.");
        }

        return new Arguments
        {
            Action = CliAction.Query,
            Kind = kind,
            Query = query,
            Json = json,
            NoCache = noCache,
            Server = server,
            Bootstrap = bootstrap,
            Timeout = timeout,
        };
    }

    /// <summary>Picks the query type for <c>rdap &lt;query&gt;</c> without a command.</summary>
    internal static QueryKind Guess(string query)
    {
        var text = query.Trim();
        if (AsnPattern().IsMatch(text))
        {
            return QueryKind.Asn;
        }

        var slash = text.IndexOf('/', StringComparison.Ordinal);
        if (IPAddress.TryParse(slash < 0 ? text : text[..slash], out _) && (text.Contains(':', StringComparison.Ordinal) || text.Count(c => c == '.') == 3))
        {
            return QueryKind.Ip;
        }

        return text.Contains('.', StringComparison.Ordinal) ? QueryKind.Domain : QueryKind.Entity;
    }

    private static QueryKind ParseKind(string command) => command.ToUpperInvariant() switch
    {
        "DOMAIN" or "D" => QueryKind.Domain,
        "NAMESERVER" or "NS" => QueryKind.Nameserver,
        "IP" or "NETWORK" => QueryKind.Ip,
        "ASN" or "AS" or "AUTNUM" => QueryKind.Asn,
        "ENTITY" or "E" => QueryKind.Entity,
        _ => throw new UsageException($"Unknown command '{command}'. Use domain, nameserver, ip, asn or entity."),
    };

    private static (string Name, string? Inline) SplitOption(string arg)
    {
        var equals = arg.IndexOf('=', StringComparison.Ordinal);
        return arg.StartsWith("--", StringComparison.Ordinal) && equals > 2
            ? (arg[..equals], arg[(equals + 1)..])
            : (arg, null);
    }

    private static string Value(IReadOnlyList<string> args, ref int index, string name, string? inline)
    {
        if (inline is not null)
        {
            return inline;
        }

        if (index + 1 >= args.Count)
        {
            throw new UsageException($"{name} needs a value.");
        }

        index++;
        return args[index];
    }

    private static Uri ParseUri(string name, string text)
    {
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            throw new UsageException($"{name} expects an http(s) URL, got '{text}'.");
        }

        return uri;
    }

    [GeneratedRegex("^(?:AS)?[0-9]{1,10}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AsnPattern();
}

/// <summary>Invalid command line; reported with exit code 2.</summary>
internal sealed class UsageException : Exception
{
    public UsageException()
    {
    }

    public UsageException(string message)
        : base(message)
    {
    }

    public UsageException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
