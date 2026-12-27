using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Rdap.Bootstrap;
using Rdap.Models;

namespace Rdap.Cli;

/// <summary>The <c>rdap</c> command; separated from <c>Main</c> so tests can drive it.</summary>
internal static class CommandLine
{
    public const int Success = 0;
    public const int NotFound = 1;
    public const int UsageError = 2;
    public const int Failure = 3;
    public const int Cancelled = 130;

    private const string Usage = """
        Usage: rdap [command] <query> [options]

        Commands:
          domain <name>         Domain registration, e.g. example.com or bücher.example
          nameserver <host>     Name server, e.g. ns1.example.com (alias: ns)
          ip <address[/len]>    IP network, e.g. 192.0.2.1 or 2001:db8::/32
          asn <number>          Autonomous system, e.g. 64496 or AS64496
          entity <handle>       Contact or organisation by handle (uses IANA object tags)

        Without a command the query type is guessed (ASN, IP address, domain, entity).

        Options:
          -j, --json            Print the server's JSON response
          -s, --server <url>    Query this RDAP base URL instead of using bootstrap
              --bootstrap <url> Bootstrap file location (default https://data.iana.org/rdap/)
          -t, --timeout <sec>   Per-request timeout in seconds (default 30)
              --no-cache        Do not read or write the on-disk bootstrap cache
          -h, --help            Show this help
          -V, --version         Show the version

        Exit codes: 0 found, 1 not found, 2 usage error, 3 other error, 130 cancelled.
        The bootstrap cache lives in $RDAP_CACHE_DIR, else $XDG_CACHE_HOME/rdap-dotnet,
        else the local application data folder.
        """;

    public static async Task<int> RunAsync(
        IReadOnlyList<string> args,
        TextWriter stdout,
        TextWriter stderr,
        HttpMessageHandler? handler,
        CancellationToken cancellationToken)
    {
        Arguments arguments;
        try
        {
            arguments = Arguments.Parse(args);
        }
        catch (UsageException ex)
        {
            await stderr.WriteLineAsync("rdap: " + ex.Message).ConfigureAwait(false);
            await stderr.WriteLineAsync("Try 'rdap --help'.").ConfigureAwait(false);
            return UsageError;
        }

        switch (arguments.Action)
        {
            case CliAction.Help:
                await stdout.WriteLineAsync(Usage).ConfigureAwait(false);
                return Success;
            case CliAction.Version:
                await stdout.WriteLineAsync("rdap " + Version()).ConfigureAwait(false);
                return Success;
        }

        using var http = handler is null ? RdapClient.CreateHttpClient() : new HttpClient(handler, disposeHandler: false);
        var options = new RdapClientOptions { ServiceBaseUri = arguments.Server };
        if (arguments.Bootstrap is not null)
        {
            options.BootstrapBaseUri = arguments.Bootstrap;
        }

        if (arguments.Timeout is { } timeout)
        {
            options.Timeout = timeout;
        }

        var cacheDirectory = arguments.NoCache ? null : CacheDirectory();
        var bootstrap = new RdapBootstrap(cacheDirectory is null ? null : new FileBootstrapStore(cacheDirectory));
        using var client = new RdapClient(http, options, bootstrap);

        try
        {
            var result = await QueryAsync(client, arguments, cancellationToken).ConfigureAwait(false);
            var output = arguments.Json ? PrettyJson(result.RawJson) : TextOutput.Format(result);
            await stdout.WriteLineAsync(output).ConfigureAwait(false);
            return Success;
        }
        catch (RdapNotFoundException ex)
        {
            await stderr.WriteLineAsync("rdap: not found: " + ex.Message).ConfigureAwait(false);
            return NotFound;
        }
        catch (ArgumentException ex)
        {
            await stderr.WriteLineAsync("rdap: " + ex.Message).ConfigureAwait(false);
            return UsageError;
        }
        catch (RdapException ex)
        {
            await stderr.WriteLineAsync("rdap: " + ex.Message).ConfigureAwait(false);
            return Failure;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await stderr.WriteLineAsync("rdap: cancelled").ConfigureAwait(false);
            return Cancelled;
        }
    }

    private static async Task<RdapObject> QueryAsync(RdapClient client, Arguments arguments, CancellationToken cancellationToken)
    {
        var query = arguments.Query;
        switch (arguments.Kind)
        {
            case QueryKind.Domain:
                return await client.GetDomainAsync(query, cancellationToken).ConfigureAwait(false);
            case QueryKind.Nameserver:
                return await client.GetNameserverAsync(query, cancellationToken).ConfigureAwait(false);
            case QueryKind.Asn:
                var digits = query.StartsWith("AS", StringComparison.OrdinalIgnoreCase) ? query[2..] : query;
                if (!uint.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var asn))
                {
                    throw new ArgumentException($"'{query}' is not an AS number.", nameof(arguments));
                }

                return await client.GetAutnumAsync(asn, cancellationToken).ConfigureAwait(false);
            case QueryKind.Ip:
                var slash = query.IndexOf('/', StringComparison.Ordinal);
                if (!IPAddress.TryParse(slash < 0 ? query : query[..slash], out var address))
                {
                    throw new ArgumentException($"'{query}' is not an IP address or CIDR prefix.", nameof(arguments));
                }

                if (slash < 0)
                {
                    return await client.GetIpNetworkAsync(address, cancellationToken).ConfigureAwait(false);
                }

                if (!int.TryParse(query.AsSpan(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var length))
                {
                    throw new ArgumentException($"'{query}' has an invalid prefix length.", nameof(arguments));
                }

                return await client.GetIpNetworkAsync(address, length, cancellationToken).ConfigureAwait(false);
            default:
                return await client.GetEntityAsync(query, cancellationToken).ConfigureAwait(false);
        }
    }

    internal static string PrettyJson(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return "{}";
        }

        using var document = JsonDocument.Parse(raw);
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            document.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    internal static string? CacheDirectory()
    {
        var explicitDirectory = Environment.GetEnvironmentVariable("RDAP_CACHE_DIR");
        if (!string.IsNullOrWhiteSpace(explicitDirectory))
        {
            return explicitDirectory;
        }

        var root = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
        if (string.IsNullOrWhiteSpace(root))
        {
            root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }

        return string.IsNullOrWhiteSpace(root) ? null : Path.Combine(root, "rdap-dotnet", "bootstrap");
    }

    private static string Version()
    {
        var version = typeof(CommandLine).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        var plus = version.IndexOf('+', StringComparison.Ordinal);
        return plus < 0 ? version : version[..plus];
    }
}
