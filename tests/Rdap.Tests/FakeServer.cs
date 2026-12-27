using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace Rdap.Tests;

/// <summary>
/// In-memory HTTP handler: canned responses per absolute URL, records requests.
/// </summary>
public sealed class FakeServer : HttpMessageHandler
{
    public const string BootstrapBase = "https://bootstrap.example.net/rdap/";

    private readonly ConcurrentDictionary<string, Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>> _routes =
        new(StringComparer.Ordinal);

    public ConcurrentQueue<RecordedRequest> Requests { get; } = new();

    public static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    public static HttpResponseMessage JsonResponse(string body, HttpStatusCode status = HttpStatusCode.OK, string mediaType = "application/rdap+json") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };

    public FakeServer Map(string url, Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        _routes[url] = (request, _) => Task.FromResult(responder(request));
        return this;
    }

    public FakeServer MapAsync(string url, Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
    {
        _routes[url] = responder;
        return this;
    }

    public FakeServer Json(string url, string body, HttpStatusCode status = HttpStatusCode.OK) =>
        Map(url, _ => JsonResponse(body, status));

    public FakeServer WithBootstrap()
    {
        foreach (var name in new[] { "dns", "ipv4", "ipv6", "asn", "object-tags" })
        {
            var body = Fixture("bootstrap-" + name + ".json");
            Map(BootstrapBase + name + ".json", _ => JsonResponse(body, HttpStatusCode.OK, "application/json"));
        }

        return this;
    }

    public int Count(string url) => Requests.Count(r => r.Uri.AbsoluteUri == url);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var uri = request.RequestUri!;
        Requests.Enqueue(new RecordedRequest(
            uri,
            request.Headers.Accept.ToString(),
            request.Headers.IfNoneMatch.ToString(),
            request.Headers.IfModifiedSince));

        if (!_routes.TryGetValue(uri.AbsoluteUri, out var route))
        {
            return new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                RequestMessage = request,
                Content = new StringContent("no route for " + uri.AbsoluteUri),
            };
        }

        var response = await route(request, cancellationToken);
        response.RequestMessage ??= request;
        return response;
    }
}

public sealed record RecordedRequest(Uri Uri, string Accept, string IfNoneMatch, DateTimeOffset? IfModifiedSince);

/// <summary>A clock the tests can move forward.</summary>
public sealed class ManualTimeProvider : TimeProvider
{
    private DateTimeOffset _now = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
