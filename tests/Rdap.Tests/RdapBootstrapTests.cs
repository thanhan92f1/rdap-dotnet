using System.Net;
using System.Net.Http.Headers;
using Rdap.Bootstrap;

namespace Rdap.Tests;

public sealed class RdapBootstrapTests
{
    private const string DnsUrl = FakeServer.BootstrapBase + "dns.json";
    private const string DomainUrl = "https://rdap.example.net/rdap/domain/example.com";

    private static TestContext WithDomain(IBootstrapStore? store = null)
    {
        var context = new TestContext(store: store);
        context.Server.Json(DomainUrl, FakeServer.Fixture("domain-example.com.json"));
        return context;
    }

    [Fact]
    public async Task Downloads_each_registry_once_while_fresh()
    {
        using var context = WithDomain();
        await context.Client.GetDomainAsync("example.com");
        await context.Client.GetDomainAsync("example.com");
        context.Time.Advance(TimeSpan.FromHours(23));
        await context.Client.GetDomainAsync("example.com");

        Assert.Equal(1, context.Server.Count(DnsUrl));
        Assert.Equal(3, context.Server.Count(DomainUrl));
        Assert.Contains("application/json", context.Server.Requests.First().Accept, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Revalidates_with_the_etag_after_max_age()
    {
        using var context = WithDomain();
        var body = FakeServer.Fixture("bootstrap-dns.json");
        context.Server.Map(DnsUrl, request =>
        {
            if (request.Headers.IfNoneMatch.Count > 0)
            {
                var notModified = new HttpResponseMessage(HttpStatusCode.NotModified);
                notModified.Headers.CacheControl = new CacheControlHeaderValue { MaxAge = TimeSpan.FromHours(1) };
                return notModified;
            }

            var response = FakeServer.JsonResponse(body, HttpStatusCode.OK, "application/json");
            response.Headers.ETag = new EntityTagHeaderValue("\"v1\"");
            response.Headers.CacheControl = new CacheControlHeaderValue { MaxAge = TimeSpan.FromHours(1) };
            response.Content.Headers.LastModified = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);
            return response;
        });

        await context.Client.GetDomainAsync("example.com");
        context.Time.Advance(TimeSpan.FromMinutes(59));
        await context.Client.GetDomainAsync("example.com");
        Assert.Equal(1, context.Server.Count(DnsUrl));

        context.Time.Advance(TimeSpan.FromMinutes(2));
        await context.Client.GetDomainAsync("example.com");
        var bootstrapRequests = context.Server.Requests.Where(r => r.Uri.AbsoluteUri == DnsUrl).ToList();
        Assert.Equal(2, bootstrapRequests.Count);
        Assert.Equal("\"v1\"", bootstrapRequests[1].IfNoneMatch);
        Assert.Equal(new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero), bootstrapRequests[1].IfModifiedSince);

        // The 304 extended the lifetime by another hour.
        context.Time.Advance(TimeSpan.FromMinutes(30));
        await context.Client.GetDomainAsync("example.com");
        Assert.Equal(2, context.Server.Count(DnsUrl));
    }

    [Fact]
    public async Task Default_lifetime_applies_without_cache_headers()
    {
        using var context = WithDomain();
        await context.Client.GetDomainAsync("example.com");
        context.Time.Advance(TimeSpan.FromHours(25));
        await context.Client.GetDomainAsync("example.com");
        Assert.Equal(2, context.Server.Count(DnsUrl));
        Assert.Equal(TimeSpan.FromHours(24), context.Bootstrap.DefaultLifetime);
    }

    [Fact]
    public async Task Stale_copy_is_used_when_the_refresh_fails()
    {
        using var context = WithDomain();
        await context.Client.GetDomainAsync("example.com");
        context.Server.Map(DnsUrl, _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        context.Time.Advance(TimeSpan.FromDays(2));

        var domain = await context.Client.GetDomainAsync("example.com");
        Assert.Equal("EXAMPLE.COM", domain.LdhName);

        // The failed refresh is retried only after a back-off.
        await context.Client.GetDomainAsync("example.com");
        Assert.Equal(2, context.Server.Count(DnsUrl));
    }

    [Fact]
    public async Task Missing_registry_without_cache_throws()
    {
        using var context = new TestContext(withBootstrap: false);
        var ex = await Assert.ThrowsAsync<RdapBootstrapException>(() => context.Client.GetDomainAsync("example.com"));
        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task Invalid_registry_without_cache_throws()
    {
        using var context = new TestContext(withBootstrap: false);
        context.Server.Json(DnsUrl, "{ not json");
        await Assert.ThrowsAsync<RdapBootstrapException>(() => context.Client.GetDomainAsync("example.com"));
    }

    [Fact]
    public async Task Concurrent_lookups_share_one_download()
    {
        using var context = WithDomain();
        var body = FakeServer.Fixture("bootstrap-dns.json");
        context.Server.MapAsync(DnsUrl, async (_, token) =>
        {
            await Task.Delay(200, token);
            return FakeServer.JsonResponse(body, HttpStatusCode.OK, "application/json");
        });

        var lookups = Enumerable.Range(0, 10).Select(_ => context.Client.GetDomainAsync("example.com"));
        var results = await Task.WhenAll(lookups);

        Assert.All(results, r => Assert.Equal("EXAMPLE.COM", r.LdhName));
        Assert.Equal(1, context.Server.Count(DnsUrl));
    }

    [Fact]
    public async Task Clear_forces_a_new_download()
    {
        using var context = WithDomain();
        await context.Client.GetDomainAsync("example.com");
        context.Bootstrap.Clear();
        await context.Client.GetDomainAsync("example.com");
        Assert.Equal(2, context.Server.Count(DnsUrl));
    }

    [Fact]
    public void Rejects_a_non_positive_lifetime()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RdapBootstrap(defaultLifetime: TimeSpan.Zero));
    }
}
