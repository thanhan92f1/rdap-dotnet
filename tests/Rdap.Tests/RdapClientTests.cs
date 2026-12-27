using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Rdap.Tests;

public sealed class RdapClientTests
{
    private const string DomainUrl = "https://rdap.example.net/rdap/domain/example.com";

    [Fact]
    public async Task Domain_lookup_uses_bootstrap_and_records_the_source()
    {
        using var context = new TestContext();
        var body = FakeServer.Fixture("domain-example.com.json");
        context.Server.Json(DomainUrl, body);

        var domain = await context.Client.GetDomainAsync("Example.COM.");

        Assert.Equal("EXAMPLE.COM", domain.LdhName);
        Assert.Equal(body, domain.RawJson);
        Assert.Equal(new Uri(DomainUrl), domain.SourceUri);
        var request = context.Server.Requests.Last();
        Assert.Contains("application/rdap+json", request.Accept, StringComparison.Ordinal);
        Assert.Contains("application/json; q=0.8", request.Accept, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unicode_domains_are_queried_as_punycode()
    {
        using var context = new TestContext();
        context.Server.Json("https://rdap.example.net/example-tld/domain/xn--bcher-kva.example", "{\"objectClassName\":\"domain\",\"ldhName\":\"xn--bcher-kva.example\",\"unicodeName\":\"bücher.example\"}");

        var domain = await context.Client.GetDomainAsync("Bücher.example");

        Assert.Equal("bücher.example", domain.UnicodeName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".")]
    [InlineData("exa mple.com")]
    [InlineData("example..com")]
    public async Task Invalid_domains_are_rejected(string name)
    {
        using var context = new TestContext();
        await Assert.ThrowsAsync<ArgumentException>(() => context.Client.GetDomainAsync(name));
        Assert.Empty(context.Server.Requests);
    }

    [Fact]
    public async Task Unknown_tld_is_a_bootstrap_error()
    {
        using var context = new TestContext();
        var ex = await Assert.ThrowsAsync<RdapBootstrapException>(() => context.Client.GetDomainAsync("example.invalid"));
        Assert.Contains("example.invalid", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nameserver_lookup()
    {
        using var context = new TestContext();
        context.Server.Json("https://rdap.example.net/rdap/nameserver/ns1.example.com", FakeServer.Fixture("nameserver-ns1.example.com.json"));

        var nameserver = await context.Client.GetNameserverAsync("NS1.example.com");

        Assert.Equal("192.0.2.53", nameserver.IpAddresses!.V4[0]);
    }

    [Fact]
    public async Task Ip_address_lookup()
    {
        using var context = new TestContext();
        context.Server.Json("https://rdap.example.net/test-net-1/ip/192.0.2.1", FakeServer.Fixture("ip-192.0.2.0.json"));

        var network = await context.Client.GetIpNetworkAsync(IPAddress.Parse("192.0.2.1"));

        Assert.Equal("TEST-NET-1", network.Name);
    }

    [Fact]
    public async Task Ip_prefix_lookup_masks_host_bits()
    {
        using var context = new TestContext();
        context.Server.Json("https://rdap.example.net/test-net-1/ip/192.0.2.0/24", FakeServer.Fixture("ip-192.0.2.0.json"));

        var network = await context.Client.GetIpNetworkAsync(IPAddress.Parse("192.0.2.77"), 24);

        Assert.Equal("192.0.2.0/24", network.Cidrs[0].Notation);
    }

    [Fact]
    public async Task Ipv6_and_mapped_ipv4_lookups()
    {
        using var context = new TestContext();
        context.Server.Json("https://rdap.example.net/v6-doc/ip/2001:db8::/48", "{\"objectClassName\":\"ip network\",\"ipVersion\":\"v6\"}");
        context.Server.Json("https://rdap.example.net/test-net-1/ip/192.0.2.9", "{\"objectClassName\":\"ip network\",\"ipVersion\":\"v4\"}");

        var v6 = await context.Client.GetIpNetworkAsync(IPAddress.Parse("2001:db8::1"), 48);
        var mapped = await context.Client.GetIpNetworkAsync(IPAddress.Parse("::ffff:192.0.2.9"));

        Assert.Equal("v6", v6.IpVersion);
        Assert.Equal("v4", mapped.IpVersion);
    }

    [Fact]
    public async Task Prefix_length_is_validated()
    {
        using var context = new TestContext();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => context.Client.GetIpNetworkAsync(IPAddress.Parse("192.0.2.0"), 33));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => context.Client.GetIpNetworkAsync(IPAddress.Parse("2001:db8::"), -1));
    }

    [Fact]
    public async Task Autnum_lookup()
    {
        using var context = new TestContext();
        context.Server.Json("https://rdap.example.net/asn-doc/autnum/64496", FakeServer.Fixture("autnum-64496.json"));

        var autnum = await context.Client.GetAutnumAsync(64496);

        Assert.Equal("AS64496", autnum.Handle);
    }

    [Fact]
    public async Task Entity_lookup_uses_the_object_tag()
    {
        using var context = new TestContext();
        context.Server.Json("https://rdap.example.net/tags/entity/EX1-EXAMPLE", FakeServer.Fixture("entity-EX1-EXAMPLE.json"));

        var entity = await context.Client.GetEntityAsync(" EX1-EXAMPLE ");

        Assert.Equal("Jane Example", entity.Contact!.FullName);
        await Assert.ThrowsAsync<RdapBootstrapException>(() => context.Client.GetEntityAsync("NOTAG"));
        await Assert.ThrowsAsync<RdapBootstrapException>(() => context.Client.GetEntityAsync("EX1-OTHER"));
    }

    [Fact]
    public async Task Fixed_service_skips_bootstrap_and_escapes_handles()
    {
        using var context = new TestContext(o => o.ServiceBaseUri = new Uri("https://rdap.example.org/base"), withBootstrap: false);
        context.Server.Json("https://rdap.example.org/base/entity/A%20B%2FC", "{\"objectClassName\":\"entity\",\"handle\":\"A B/C\"}");

        var entity = await context.Client.GetEntityAsync("A B/C");

        Assert.Equal("A B/C", entity.Handle);
        Assert.DoesNotContain(context.Server.Requests, r => r.Uri.Host == "bootstrap.example.net");
    }

    [Fact]
    public async Task Not_found_carries_the_rdap_error()
    {
        using var context = new TestContext();
        context.Server.Json(DomainUrl, FakeServer.Fixture("error-404.json"), HttpStatusCode.NotFound);

        var ex = await Assert.ThrowsAsync<RdapNotFoundException>(() => context.Client.GetDomainAsync("example.com"));

        Assert.Equal(404, ex.StatusCode);
        Assert.Equal(404, ex.ErrorCode);
        Assert.Equal("Not Found", ex.ErrorTitle);
        Assert.Equal("The domain you requested is not registered here.", Assert.Single(ex.ErrorDescription));
        Assert.Equal(new Uri(DomainUrl), ex.RequestUri);
    }

    [Fact]
    public async Task Server_errors_without_a_body_are_reported()
    {
        using var context = new TestContext();
        context.Server.Map(DomainUrl, _ => new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("<html>bad gateway</html>") });

        var ex = await Assert.ThrowsAsync<RdapException>(() => context.Client.GetDomainAsync("example.com"));

        Assert.IsType<RdapException>(ex);
        Assert.Equal(502, ex.StatusCode);
        Assert.Null(ex.ErrorCode);
        Assert.Empty(ex.ErrorDescription);
    }

    [Fact]
    public async Task Invalid_json_is_an_rdap_error()
    {
        using var context = new TestContext();
        context.Server.Json(DomainUrl, "{ \"ldhName\": ");
        var ex = await Assert.ThrowsAsync<RdapException>(() => context.Client.GetDomainAsync("example.com"));
        Assert.Equal(200, ex.StatusCode);

        context.Server.Json(DomainUrl, "null");
        await Assert.ThrowsAsync<RdapException>(() => context.Client.GetDomainAsync("example.com"));
    }

    [Fact]
    public async Task Rate_limit_is_retried_after_the_requested_delay()
    {
        using var context = new TestContext();
        var attempts = 0;
        var body = FakeServer.Fixture("domain-example.com.json");
        context.Server.Map(DomainUrl, _ =>
        {
            if (++attempts < 3)
            {
                var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                limited.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero);
                return limited;
            }

            return FakeServer.JsonResponse(body);
        });

        var domain = await context.Client.GetDomainAsync("example.com");

        Assert.Equal("EXAMPLE.COM", domain.LdhName);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task Rate_limit_gives_up_after_the_retry_budget()
    {
        using var context = new TestContext(o => o.MaxRateLimitRetries = 1);
        context.Server.Map(DomainUrl, _ =>
        {
            var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            limited.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero);
            return limited;
        });

        var ex = await Assert.ThrowsAsync<RdapRateLimitedException>(() => context.Client.GetDomainAsync("example.com"));

        Assert.Equal(TimeSpan.Zero, ex.RetryAfter);
        Assert.Equal(429, ex.StatusCode);
        Assert.Equal(2, context.Server.Count(DomainUrl));
    }

    [Fact]
    public async Task Rate_limit_with_a_long_delay_fails_immediately()
    {
        using var context = new TestContext();
        context.Server.Map(DomainUrl, _ =>
        {
            var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            limited.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(10));
            return limited;
        });

        var ex = await Assert.ThrowsAsync<RdapRateLimitedException>(() => context.Client.GetDomainAsync("example.com"));

        Assert.Equal(TimeSpan.FromMinutes(10), ex.RetryAfter);
        Assert.Equal(1, context.Server.Count(DomainUrl));
    }

    [Fact]
    public async Task Rate_limit_without_retry_after_has_no_delay_value()
    {
        using var context = new TestContext(o => o.MaxRateLimitRetries = 0);
        context.Server.Map(DomainUrl, _ => new HttpResponseMessage(HttpStatusCode.TooManyRequests));

        var ex = await Assert.ThrowsAsync<RdapRateLimitedException>(() => context.Client.GetDomainAsync("example.com"));

        Assert.Null(ex.RetryAfter);
    }

    [Theory]
    [InlineData(HttpStatusCode.MovedPermanently)]
    [InlineData(HttpStatusCode.Found)]
    [InlineData(HttpStatusCode.SeeOther)]
    [InlineData(HttpStatusCode.TemporaryRedirect)]
    [InlineData(HttpStatusCode.PermanentRedirect)]
    public async Task Redirects_are_followed(HttpStatusCode status)
    {
        using var context = new TestContext();
        context.Server.Map(DomainUrl, _ => Redirect(status, "https://rdap.example.org/registry/domain/example.com"));
        context.Server.Json("https://rdap.example.org/registry/domain/example.com", FakeServer.Fixture("domain-example.com.json"));

        var domain = await context.Client.GetDomainAsync("example.com");

        Assert.Equal(new Uri("https://rdap.example.org/registry/domain/example.com"), domain.SourceUri);
    }

    [Fact]
    public async Task Relative_redirects_are_resolved()
    {
        using var context = new TestContext();
        context.Server.Map(DomainUrl, _ => Redirect(HttpStatusCode.Found, "/v2/domain/example.com"));
        context.Server.Json("https://rdap.example.net/v2/domain/example.com", FakeServer.Fixture("domain-example.com.json"));

        var domain = await context.Client.GetDomainAsync("example.com");

        Assert.Equal("EXAMPLE.COM", domain.LdhName);
    }

    [Fact]
    public async Task Redirect_to_http_is_refused_unless_allowed()
    {
        using (var strict = new TestContext())
        {
            strict.Server.Map(DomainUrl, _ => Redirect(HttpStatusCode.Found, "http://rdap.example.org/domain/example.com"));
            var ex = await Assert.ThrowsAsync<RdapException>(() => strict.Client.GetDomainAsync("example.com"));
            Assert.Contains("insecure", ex.Message, StringComparison.Ordinal);
            Assert.Equal(0, strict.Server.Count("http://rdap.example.org/domain/example.com"));
        }

        using var relaxed = new TestContext(o => o.AllowInsecureRedirects = true);
        relaxed.Server.Map(DomainUrl, _ => Redirect(HttpStatusCode.Found, "http://rdap.example.org/domain/example.com"));
        relaxed.Server.Json("http://rdap.example.org/domain/example.com", FakeServer.Fixture("domain-example.com.json"));
        Assert.Equal("EXAMPLE.COM", (await relaxed.Client.GetDomainAsync("example.com")).LdhName);
    }

    [Fact]
    public async Task Redirect_loops_stop_at_the_limit()
    {
        using var context = new TestContext(o => o.MaxRedirects = 3);
        context.Server.Map(DomainUrl, _ => Redirect(HttpStatusCode.Found, DomainUrl));

        var ex = await Assert.ThrowsAsync<RdapException>(() => context.Client.GetDomainAsync("example.com"));

        Assert.Contains("Too many redirects", ex.Message, StringComparison.Ordinal);
        Assert.Equal(4, context.Server.Count(DomainUrl));
    }

    [Fact]
    public async Task Redirect_without_location_or_with_odd_scheme_fails()
    {
        using var context = new TestContext();
        context.Server.Map(DomainUrl, _ => new HttpResponseMessage(HttpStatusCode.Found));
        await Assert.ThrowsAsync<RdapException>(() => context.Client.GetDomainAsync("example.com"));

        context.Server.Map(DomainUrl, _ => Redirect(HttpStatusCode.Found, "ftp://rdap.example.org/domain/example.com"));
        var ex = await Assert.ThrowsAsync<RdapException>(() => context.Client.GetDomainAsync("example.com"));
        Assert.Contains("scheme", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Slow_servers_time_out()
    {
        using var context = new TestContext(o => o.Timeout = TimeSpan.FromMilliseconds(100));
        context.Server.MapAsync(DomainUrl, async (_, token) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), token);
            return FakeServer.JsonResponse("{}");
        });

        var ex = await Assert.ThrowsAsync<RdapTimeoutException>(() => context.Client.GetDomainAsync("example.com"));

        Assert.Equal(new Uri(DomainUrl), ex.RequestUri);
    }

    [Fact]
    public async Task Caller_cancellation_is_not_a_timeout()
    {
        using var context = new TestContext();
        using var cancellation = new CancellationTokenSource();
        context.Server.MapAsync(DomainUrl, async (_, token) =>
        {
            await cancellation.CancelAsync();
            await Task.Delay(TimeSpan.FromSeconds(30), token);
            return FakeServer.JsonResponse("{}");
        });

        var ex = await Record.ExceptionAsync(() => context.Client.GetDomainAsync("example.com", cancellation.Token));

        Assert.IsAssignableFrom<OperationCanceledException>(ex);
    }

    [Fact]
    public async Task Oversized_responses_are_rejected()
    {
        using var context = new TestContext(o => o.MaxResponseBytes = 1000);
        context.Server.Json(DomainUrl, FakeServer.Fixture("domain-example.com.json"));
        var ex = await Assert.ThrowsAsync<RdapException>(() => context.Client.GetDomainAsync("example.com"));
        Assert.Contains("larger than 1000 bytes", ex.Message, StringComparison.Ordinal);

        // Without Content-Length the limit is enforced while streaming.
        context.Server.Map(DomainUrl, _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new UnseekableStream(Encoding.UTF8.GetBytes(new string(' ', 5000) + "{}"))),
        });
        ex = await Assert.ThrowsAsync<RdapException>(() => context.Client.GetDomainAsync("example.com"));
        Assert.Contains("larger than 1000 bytes", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Transport_errors_are_wrapped()
    {
        using var context = new TestContext();
        context.Server.Map(DomainUrl, _ => throw new HttpRequestException("connection refused"));

        var ex = await Assert.ThrowsAsync<RdapException>(() => context.Client.GetDomainAsync("example.com"));

        Assert.IsType<HttpRequestException>(ex.InnerException);
    }

    [Fact]
    public void Options_are_validated()
    {
        using var http = new HttpClient();
        Assert.Throws<ArgumentException>(() => new RdapClient(http, new RdapClientOptions { Timeout = TimeSpan.Zero }));
        Assert.Throws<ArgumentException>(() => new RdapClient(http, new RdapClientOptions { MaxRedirects = -1 }));
        Assert.Throws<ArgumentException>(() => new RdapClient(http, new RdapClientOptions { ServiceBaseUri = new Uri("/rdap", UriKind.Relative) }));
        Assert.Throws<ArgumentNullException>(() => new RdapClient(null!));
        using var owned = new RdapClient();
    }

    private static HttpResponseMessage Redirect(HttpStatusCode status, string location)
    {
        var response = new HttpResponseMessage(status);
        response.Headers.Location = new Uri(location, location.StartsWith('/') ? UriKind.Relative : UriKind.Absolute);
        return response;
    }

    /// <summary>A stream without a known length, so the content has no Content-Length.</summary>
    private sealed class UnseekableStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;
    }
}
