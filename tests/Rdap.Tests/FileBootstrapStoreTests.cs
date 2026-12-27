using System.Net;
using Rdap.Bootstrap;

namespace Rdap.Tests;

public sealed class FileBootstrapStoreTests : IDisposable
{
    private const string DnsUrl = FakeServer.BootstrapBase + "dns.json";
    private const string DomainUrl = "https://rdap.example.net/rdap/domain/example.com";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "rdap-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public async Task A_second_process_reuses_the_stored_file()
    {
        var store = new FileBootstrapStore(_directory);
        using (var first = new TestContext(store: store))
        {
            first.Server.Json(DomainUrl, FakeServer.Fixture("domain-example.com.json"));
            await first.Client.GetDomainAsync("example.com");
        }

        Assert.Single(Directory.GetFiles(_directory, "dns-*.json"));

        using var second = new TestContext(store: new FileBootstrapStore(_directory), withBootstrap: false);
        second.Server.Json(DomainUrl, FakeServer.Fixture("domain-example.com.json"));
        var domain = await second.Client.GetDomainAsync("example.com");

        Assert.Equal("EXAMPLE.COM", domain.LdhName);
        Assert.Equal(0, second.Server.Count(DnsUrl));
    }

    [Fact]
    public async Task Round_trips_entries()
    {
        var store = new FileBootstrapStore(_directory);
        var baseUri = new Uri(FakeServer.BootstrapBase);
        var entry = new BootstrapCacheEntry("{\"services\":[]}", "\"abc\"", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1));

        Assert.Null(await store.LoadAsync(baseUri, BootstrapRegistryKind.Asn, CancellationToken.None));
        await store.SaveAsync(baseUri, BootstrapRegistryKind.Asn, entry, CancellationToken.None);
        Assert.Equal(entry, await store.LoadAsync(baseUri, BootstrapRegistryKind.Asn, CancellationToken.None));
        Assert.Null(await store.LoadAsync(new Uri("https://other.example.net/"), BootstrapRegistryKind.Asn, CancellationToken.None));
        Assert.Equal(_directory, store.Directory);
    }

    [Fact]
    public async Task Corrupt_files_are_ignored()
    {
        var store = new FileBootstrapStore(_directory);
        var baseUri = new Uri(FakeServer.BootstrapBase);
        await store.SaveAsync(baseUri, BootstrapRegistryKind.Dns, new BootstrapCacheEntry("{}", null, null, DateTimeOffset.MaxValue), CancellationToken.None);
        foreach (var file in Directory.GetFiles(_directory))
        {
            await File.WriteAllTextAsync(file, "{ corrupt");
        }

        Assert.Null(await store.LoadAsync(baseUri, BootstrapRegistryKind.Dns, CancellationToken.None));

        using var context = new TestContext(store: store);
        context.Server.Json(DomainUrl, FakeServer.Fixture("domain-example.com.json"));
        await context.Client.GetDomainAsync("example.com");
        Assert.Equal(1, context.Server.Count(DnsUrl));
    }

    [Fact]
    public async Task Expired_stored_files_are_revalidated()
    {
        var store = new FileBootstrapStore(_directory);
        var baseUri = new Uri(FakeServer.BootstrapBase);
        var stale = new BootstrapCacheEntry(FakeServer.Fixture("bootstrap-dns.json"), "\"old\"", null, DateTimeOffset.UnixEpoch);
        await store.SaveAsync(baseUri, BootstrapRegistryKind.Dns, stale, CancellationToken.None);

        using var context = new TestContext(store: store, withBootstrap: false);
        context.Server.Map(DnsUrl, _ => new HttpResponseMessage(HttpStatusCode.NotModified));
        context.Server.Json(DomainUrl, FakeServer.Fixture("domain-example.com.json"));
        await context.Client.GetDomainAsync("example.com");

        var request = Assert.Single(context.Server.Requests, r => r.Uri.AbsoluteUri == DnsUrl);
        Assert.Equal("\"old\"", request.IfNoneMatch);
    }

    [Fact]
    public void Requires_a_directory()
    {
        Assert.Throws<ArgumentException>(() => new FileBootstrapStore(" "));
    }
}
