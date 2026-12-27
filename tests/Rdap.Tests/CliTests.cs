using System.Net;
using Rdap.Cli;

namespace Rdap.Tests;

public sealed class CliTests
{
    private const string DomainUrl = "https://rdap.example.net/rdap/domain/example.com";

    private static async Task<(int ExitCode, string Stdout, string Stderr)> Run(FakeServer server, params string[] args)
    {
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        var all = args.Concat(new[] { "--bootstrap", FakeServer.BootstrapBase, "--no-cache" }).ToArray();
        var code = await CommandLine.RunAsync(all, stdout, stderr, server, CancellationToken.None);
        return (code, stdout.ToString(), stderr.ToString());
    }

    private static FakeServer Server() => new FakeServer().WithBootstrap();

    [Fact]
    public async Task Domain_summary()
    {
        using var server = Server().Json(DomainUrl, FakeServer.Fixture("domain-example.com.json"));

        var (code, stdout, stderr) = await Run(server, "domain", "example.com");

        Assert.Equal(CommandLine.Success, code);
        Assert.Empty(stderr);
        var lines = stdout.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("Domain:       example.com", lines[0]);
        Assert.Contains("Handle:       EXAMPLE-COM-1", lines);
        Assert.Contains("Registration: 1995-08-14 04:00:00Z", lines);
        Assert.Contains("Expiration:   2030-08-13 04:00:00Z", lines);
        Assert.Contains("Nameservers:  ns1.example.net, ns2.example.net", lines);
        Assert.Contains("DNSSEC:       signed", lines);
        Assert.Contains("Registrar:    Example Registrar, Inc. (IANA ID 9999)", lines);
        Assert.Contains("Abuse:        <abuse@example.net> +1.5555550100", lines);
        Assert.Contains("Registrant:   (not disclosed)", lines);
        Assert.Equal("Server:       " + DomainUrl, lines[^1]);
        Assert.DoesNotContain(lines, l => l.StartsWith("Registrar:    9999", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Query_type_is_guessed_without_a_command()
    {
        using var server = Server()
            .Json(DomainUrl, FakeServer.Fixture("domain-example.com.json"))
            .Json("https://rdap.example.net/test-net-1/ip/192.0.2.1", FakeServer.Fixture("ip-192.0.2.0.json"))
            .Json("https://rdap.example.net/asn-doc/autnum/64496", FakeServer.Fixture("autnum-64496.json"))
            .Json("https://rdap.example.net/tags/entity/EX1-EXAMPLE", FakeServer.Fixture("entity-EX1-EXAMPLE.json"));

        Assert.Contains("Domain:       example.com", (await Run(server, "example.com")).Stdout, StringComparison.Ordinal);
        Assert.Contains("Network:      TEST-NET-1", (await Run(server, "192.0.2.1")).Stdout, StringComparison.Ordinal);
        Assert.Contains("AS number:    AS64496 - AS64511", (await Run(server, "AS64496")).Stdout, StringComparison.Ordinal);
        Assert.Contains("Name:         Jane Example", (await Run(server, "EX1-EXAMPLE")).Stdout, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("64496", "Asn")]
    [InlineData("as64496", "Asn")]
    [InlineData("192.0.2.1", "Ip")]
    [InlineData("192.0.2.0/24", "Ip")]
    [InlineData("2001:db8::/32", "Ip")]
    [InlineData("example.com", "Domain")]
    [InlineData("bücher.example", "Domain")]
    [InlineData("EX1-EXAMPLE", "Entity")]
    public void Guess(string query, string expected)
    {
        Assert.Equal(expected, Arguments.Guess(query).ToString());
    }

    [Fact]
    public async Task Ip_network_summary()
    {
        using var server = Server().Json("https://rdap.example.net/test-net-1/ip/192.0.2.0/24", FakeServer.Fixture("ip-192.0.2.0.json"));

        var (code, stdout, _) = await Run(server, "ip", "192.0.2.0/24");

        Assert.Equal(CommandLine.Success, code);
        Assert.Contains("Range:        192.0.2.0 - 192.0.2.255", stdout, StringComparison.Ordinal);
        Assert.Contains("CIDR:         192.0.2.0/24", stdout, StringComparison.Ordinal);
        Assert.Contains("Country:      ZZ", stdout, StringComparison.Ordinal);
        Assert.Contains("WHOIS:        whois.example.net", stdout, StringComparison.Ordinal);
        Assert.Contains("Registrant, Abuse: Documentation Network Operator <noc@example.net>", stdout, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Entity_and_nameserver_summaries()
    {
        using var server = Server()
            .Json("https://rdap.example.net/tags/entity/EX1-EXAMPLE", FakeServer.Fixture("entity-EX1-EXAMPLE.json"))
            .Json("https://rdap.example.net/rdap/nameserver/ns1.example.com", FakeServer.Fixture("nameserver-ns1.example.com.json"));

        var entity = (await Run(server, "entity", "EX1-EXAMPLE")).Stdout;
        Assert.Contains("Organization: Example Networks", entity, StringComparison.Ordinal);
        Assert.Contains("Email:        jane@example.com, noc@example.com", entity, StringComparison.Ordinal);
        Assert.Contains("Phone:        +1-555-555-0100;ext=102, +1-555-555-0199 (fax)", entity, StringComparison.Ordinal);
        Assert.Contains("Address:      1 Example Road, Hanoi, 100000, VN", entity, StringComparison.Ordinal);

        var nameserver = (await Run(server, "ns", "ns1.example.com")).Stdout;
        Assert.Contains("IPv4:         192.0.2.53", nameserver, StringComparison.Ordinal);
        Assert.Contains("IPv6:         2001:db8::53", nameserver, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Json_output_is_the_indented_server_response()
    {
        using var server = Server().Json("https://rdap.example.net/asn-doc/autnum/64496", "{\"objectClassName\":\"autnum\",\"handle\":\"AS64496\",\"name\":\"Bücher\"}");

        var (code, stdout, _) = await Run(server, "asn", "64496", "--json");

        Assert.Equal(CommandLine.Success, code);
        Assert.Equal("{\n  \"objectClassName\": \"autnum\",\n  \"handle\": \"AS64496\",\n  \"name\": \"Bücher\"\n}", stdout.TrimEnd().ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task Server_option_skips_bootstrap()
    {
        using var server = new FakeServer().Json("https://rdap.example.org/domain/example.com", FakeServer.Fixture("domain-example.com.json"));

        var (code, _, _) = await Run(server, "--server=https://rdap.example.org/", "-t", "5", "example.com");

        Assert.Equal(CommandLine.Success, code);
        Assert.DoesNotContain(server.Requests, r => r.Uri.Host == "bootstrap.example.net");
    }

    [Fact]
    public async Task Not_found_exits_with_1()
    {
        using var server = Server().Json(DomainUrl, FakeServer.Fixture("error-404.json"), HttpStatusCode.NotFound);

        var (code, stdout, stderr) = await Run(server, "example.com");

        Assert.Equal(CommandLine.NotFound, code);
        Assert.Empty(stdout);
        Assert.Contains("not found", stderr, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Other_errors_exit_with_3()
    {
        using var server = Server();

        var (code, _, stderr) = await Run(server, "domain", "example.invalid");

        Assert.Equal(CommandLine.Failure, code);
        Assert.Contains("No RDAP service", stderr, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--bogus", "example.com")]
    [InlineData("frobnicate", "example.com")]
    [InlineData("domain", "a", "b")]
    [InlineData("--timeout", "abc", "example.com")]
    [InlineData("--timeout", "0", "example.com")]
    [InlineData("--server", "ftp://rdap.example.org/", "example.com")]
    [InlineData("example.com", "--server")]
    [InlineData("domain", "exa mple.com")]
    [InlineData("asn", "AS-X")]
    [InlineData("ip", "192.0.2.0/abc")]
    [InlineData("ip", "192.0.2.0/40")]
    public async Task Usage_errors_exit_with_2(params string[] args)
    {
        using var server = Server();
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        var code = await CommandLine.RunAsync(args, stdout, stderr, server, CancellationToken.None);

        Assert.Equal(CommandLine.UsageError, code);
        Assert.StartsWith("rdap: ", stderr.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData]
    [InlineData("-h")]
    [InlineData("example.com", "--help")]
    public async Task Help(params string[] args)
    {
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        var code = await CommandLine.RunAsync(args, stdout, stderr, null, CancellationToken.None);

        Assert.Equal(CommandLine.Success, code);
        Assert.StartsWith("Usage: rdap", stdout.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Version()
    {
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        var code = await CommandLine.RunAsync(new[] { "--version" }, stdout, stderr, null, CancellationToken.None);

        Assert.Equal(CommandLine.Success, code);
        Assert.Matches(@"^rdap \d+\.\d+\.\d+", stdout.ToString());
    }

    [Fact]
    public async Task Cancellation_exits_with_130()
    {
        using var cancellation = new CancellationTokenSource();
        using var server = Server().MapAsync(DomainUrl, async (_, token) =>
        {
            await cancellation.CancelAsync();
            await Task.Delay(TimeSpan.FromSeconds(30), token);
            return FakeServer.JsonResponse("{}");
        });
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        var code = await CommandLine.RunAsync(new[] { "example.com", "--bootstrap", FakeServer.BootstrapBase, "--no-cache" }, stdout, stderr, server, cancellation.Token);

        Assert.Equal(CommandLine.Cancelled, code);
    }

    [Fact]
    public void Cache_directory_honours_the_environment()
    {
        var previous = Environment.GetEnvironmentVariable("RDAP_CACHE_DIR");
        try
        {
            Environment.SetEnvironmentVariable("RDAP_CACHE_DIR", "/tmp/rdap-cache-test");
            Assert.Equal("/tmp/rdap-cache-test", CommandLine.CacheDirectory());
            Environment.SetEnvironmentVariable("RDAP_CACHE_DIR", null);
            Assert.EndsWith(Path.Combine("rdap-dotnet", "bootstrap"), CommandLine.CacheDirectory(), StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("RDAP_CACHE_DIR", previous);
        }
    }
}
