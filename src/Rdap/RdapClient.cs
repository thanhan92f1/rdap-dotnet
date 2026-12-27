using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Rdap.Bootstrap;
using Rdap.Models;
using Rdap.Serialization;

namespace Rdap;

/// <summary>
/// Queries RDAP servers for domains, name servers, entities, IP networks and
/// autonomous system numbers, finding the right server through the IANA
/// bootstrap registries.
/// </summary>
/// <remarks>
/// The client is thread-safe. With <c>IHttpClientFactory</c> register it as a
/// typed client (<c>services.AddHttpClient&lt;RdapClient&gt;()</c>) and, ideally,
/// an <see cref="RdapBootstrap"/> singleton; without one the process-wide
/// <see cref="RdapBootstrap.Shared"/> cache is used.
/// </remarks>
public sealed class RdapClient : IDisposable
{

    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;
    private readonly RdapClientOptions _options;
    private readonly RdapBootstrap _bootstrap;

    /// <summary>
    /// Creates a client with its own <see cref="HttpClient"/> and default options.
    /// Automatic redirects are disabled on that client so the redirect policy of
    /// <see cref="RdapClientOptions"/> applies.
    /// </summary>
    public RdapClient()
        : this(CreateHttpClient(), null, null, ownsHttpClient: true)
    {
    }

    /// <summary>Creates a client that sends requests through <paramref name="httpClient"/>.</summary>
    /// <param name="httpClient">The HTTP client; it is not disposed by this instance.</param>
    /// <param name="options">Settings; defaults are used when <see langword="null"/>.</param>
    /// <param name="bootstrap">Bootstrap cache; <see cref="RdapBootstrap.Shared"/> when <see langword="null"/>.</param>
    public RdapClient(HttpClient httpClient, RdapClientOptions? options = null, RdapBootstrap? bootstrap = null)
        : this(httpClient, options, bootstrap, ownsHttpClient: false)
    {
    }

    private RdapClient(HttpClient httpClient, RdapClientOptions? options, RdapBootstrap? bootstrap, bool ownsHttpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _options = options ?? new RdapClientOptions();
        _options.Validate(nameof(options));
        _http = httpClient;
        _ownsHttpClient = ownsHttpClient;
        _bootstrap = bootstrap ?? RdapBootstrap.Shared;
    }

    /// <summary>Looks up a domain name. Unicode names are converted to punycode.</summary>
    /// <param name="domain">The domain, e.g. <c>example.com</c>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The domain object.</returns>
    /// <exception cref="ArgumentException">The name is not a valid domain name.</exception>
    /// <exception cref="RdapNotFoundException">The registry has no such domain.</exception>
    /// <exception cref="RdapException">The query failed.</exception>
    public async Task<RdapDomain> GetDomainAsync(string domain, CancellationToken cancellationToken = default)
    {
        var name = DomainName.ToAscii(domain, nameof(domain));
        var baseUri = await ResolveAsync(BootstrapRegistryKind.Dns, r => r.FindDomain(name), name, cancellationToken)
            .ConfigureAwait(false);
        return await QueryAsync(baseUri, "domain/" + name, RdapJsonContext.Default.RdapDomain, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Looks up a name server by host name (bootstrapped through its domain).</summary>
    /// <param name="hostName">The host name, e.g. <c>ns1.example.com</c>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The name server object.</returns>
    public async Task<RdapNameserver> GetNameserverAsync(string hostName, CancellationToken cancellationToken = default)
    {
        var name = DomainName.ToAscii(hostName, nameof(hostName));
        var baseUri = await ResolveAsync(BootstrapRegistryKind.Dns, r => r.FindDomain(name), name, cancellationToken)
            .ConfigureAwait(false);
        return await QueryAsync(baseUri, "nameserver/" + name, RdapJsonContext.Default.RdapNameserver, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Looks up the IP network that contains an address.</summary>
    /// <param name="address">An IPv4 or IPv6 address.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The most specific registered network.</returns>
    public Task<RdapIpNetwork> GetIpNetworkAsync(IPAddress address, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(address);
        return GetIpNetworkCoreAsync(address, null, cancellationToken);
    }

    /// <summary>Looks up an IP network by CIDR prefix, e.g. <c>192.0.2.0/24</c>.</summary>
    /// <param name="prefix">The network address.</param>
    /// <param name="prefixLength">The prefix length (0-32 for IPv4, 0-128 for IPv6).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The registered network.</returns>
    public Task<RdapIpNetwork> GetIpNetworkAsync(IPAddress prefix, int prefixLength, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        var maxLength = prefix.AddressFamily == AddressFamily.InterNetworkV6 ? 128 : 32;
        ArgumentOutOfRangeException.ThrowIfNegative(prefixLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(prefixLength, maxLength);
        return GetIpNetworkCoreAsync(prefix, prefixLength, cancellationToken);
    }

    /// <summary>Looks up an autonomous system number.</summary>
    /// <param name="asn">The AS number, e.g. <c>64496</c>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The AS number block that contains <paramref name="asn"/>.</returns>
    public async Task<RdapAutnum> GetAutnumAsync(uint asn, CancellationToken cancellationToken = default)
    {
        var text = asn.ToString(CultureInfo.InvariantCulture);
        var baseUri = await ResolveAsync(BootstrapRegistryKind.Asn, r => r.FindAsn(asn), "AS" + text, cancellationToken)
            .ConfigureAwait(false);
        return await QueryAsync(baseUri, "autnum/" + text, RdapJsonContext.Default.RdapAutnum, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Looks up an entity by handle. The server is found from the handle's tag
    /// suffix (RFC 8521), e.g. <c>XYZ123-ARIN</c>, unless
    /// <see cref="RdapClientOptions.ServiceBaseUri"/> is set.
    /// </summary>
    /// <param name="handle">The entity handle.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The entity object.</returns>
    public async Task<RdapEntity> GetEntityAsync(string handle, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(handle);
        var trimmed = handle.Trim();
        var dash = trimmed.LastIndexOf('-');
        var tag = dash >= 0 && dash < trimmed.Length - 1 ? trimmed[(dash + 1)..] : string.Empty;
        var baseUri = await ResolveAsync(BootstrapRegistryKind.ObjectTags, r => r.FindTag(tag), trimmed, cancellationToken)
            .ConfigureAwait(false);
        return await QueryAsync(baseUri, "entity/" + Uri.EscapeDataString(trimmed), RdapJsonContext.Default.RdapEntity, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates an <see cref="HttpClient"/> suited to RDAP: automatic redirects
    /// off (the client follows them itself) and compressed responses accepted.
    /// </summary>
    /// <returns>A new HTTP client; the caller owns it.</returns>
    public static HttpClient CreateHttpClient()
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
        };
        try
        {
            return new HttpClient(handler, disposeHandler: true) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
        }
        catch
        {
            handler.Dispose();
            throw;
        }
    }

    /// <summary>Disposes the <see cref="HttpClient"/> if this instance created it.</summary>
    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _http.Dispose();
        }

        GC.SuppressFinalize(this);
    }

    private async Task<RdapIpNetwork> GetIpNetworkCoreAsync(IPAddress address, int? prefixLength, CancellationToken cancellationToken)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
            prefixLength = prefixLength is { } length ? Math.Max(0, length - 96) : null;
        }

        var isV6 = address.AddressFamily == AddressFamily.InterNetworkV6;
        var bits = prefixLength ?? (isV6 ? 128 : 32);
        var network = IpPrefix.FromAddress(address, bits);
        var kind = isV6 ? BootstrapRegistryKind.IPv6 : BootstrapRegistryKind.IPv4;
        var label = prefixLength is null ? address.ToString() : network.ToString();
        var baseUri = await ResolveAsync(kind, r => r.FindAddress(address, bits), label, cancellationToken)
            .ConfigureAwait(false);
        var path = "ip/" + (prefixLength is null ? address.ToString() : network.ToString());
        return await QueryAsync(baseUri, path, RdapJsonContext.Default.RdapIpNetwork, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<Uri> ResolveAsync(
        BootstrapRegistryKind kind,
        Func<BootstrapRegistry, IReadOnlyList<Uri>> find,
        string query,
        CancellationToken cancellationToken)
    {
        if (_options.ServiceBaseUri is { } fixedBase)
        {
            return EnsureTrailingSlash(fixedBase);
        }

        var registry = await _bootstrap
            .GetRegistryAsync(_http, EnsureTrailingSlash(_options.BootstrapBaseUri), kind, _options.Timeout, cancellationToken)
            .ConfigureAwait(false);
        var servers = find(registry);
        if (servers.Count == 0)
        {
            throw new RdapBootstrapException($"No RDAP service is registered for '{query}' in the IANA {BootstrapRegistry.FileName(kind)} registry.");
        }

        return servers[0];
    }

    private async Task<T> QueryAsync<T>(Uri baseUri, string path, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken)
        where T : RdapObject
    {
        var (json, finalUri) = await SendAsync(new Uri(baseUri, path), cancellationToken).ConfigureAwait(false);
        T? result;
        try
        {
            result = JsonSerializer.Deserialize(json, typeInfo);
        }
        catch (JsonException ex)
        {
            throw new RdapException($"The response from {finalUri} is not a valid RDAP object: {ex.Message}", ex)
            {
                RequestUri = finalUri,
                StatusCode = 200,
            };
        }

        if (result is null)
        {
            throw new RdapException($"The response from {finalUri} is empty.") { RequestUri = finalUri, StatusCode = 200 };
        }

        result.RawJson = json;
        result.SourceUri = finalUri;
        return result;
    }

    private async Task<(string Json, Uri FinalUri)> SendAsync(Uri uri, CancellationToken cancellationToken)
    {
        var current = uri;
        var redirects = 0;
        var retries = 0;
        while (true)
        {
            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(_options.Timeout);
            using var request = new HttpRequestMessage(HttpMethod.Get, current);
            request.Headers.Accept.ParseAdd("application/rdap+json");
            request.Headers.Accept.ParseAdd("application/json;q=0.8");

            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutSource.Token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw TimeoutError(current, ex);
            }
            catch (HttpRequestException ex)
            {
                throw new RdapException($"The request to {current} failed: {ex.Message}", ex) { RequestUri = current };
            }

            using (response)
            {
                var status = (int)response.StatusCode;
                var answered = response.RequestMessage?.RequestUri ?? current;

                if (status is 301 or 302 or 303 or 307 or 308)
                {
                    current = NextLocation(answered, response, ++redirects);
                    continue;
                }

                if (status == 429)
                {
                    var delay = RetryDelay(response);
                    if (retries < _options.MaxRateLimitRetries && delay <= _options.MaxRetryDelay)
                    {
                        retries++;
                        await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                        continue;
                    }

                    throw new RdapRateLimitedException($"{answered.Host} is rate limiting requests (HTTP 429).")
                    {
                        StatusCode = status,
                        RequestUri = answered,
                        RetryAfter = response.Headers.RetryAfter is null ? null : delay,
                    };
                }

                string body;
                try
                {
                    body = await ReadBodyAsync(response, answered, timeoutSource.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
                {
                    throw TimeoutError(answered, ex);
                }

                if (response.IsSuccessStatusCode)
                {
                    return (body, answered);
                }

                throw ErrorFor(status, answered, body);
            }
        }
    }

    private Uri NextLocation(Uri current, HttpResponseMessage response, int redirects)
    {
        var location = response.Headers.Location
            ?? throw new RdapException($"{current} answered HTTP {(int)response.StatusCode} without a Location header.")
            {
                StatusCode = (int)response.StatusCode,
                RequestUri = current,
            };

        // On Unix "/path" parses as an absolute file: URI; treat it as the relative reference it is.
        var next = location.IsAbsoluteUri && !location.IsFile
            ? location
            : new Uri(current, location.OriginalString);
        if (redirects > _options.MaxRedirects)
        {
            throw new RdapException($"Too many redirects (more than {_options.MaxRedirects}) starting from {current}.")
            {
                StatusCode = (int)response.StatusCode,
                RequestUri = current,
            };
        }

        if (next.Scheme != Uri.UriSchemeHttps && next.Scheme != Uri.UriSchemeHttp)
        {
            throw new RdapException($"{current} redirected to an unsupported URI scheme: {next}.") { RequestUri = current };
        }

        if (current.Scheme == Uri.UriSchemeHttps && next.Scheme == Uri.UriSchemeHttp && !_options.AllowInsecureRedirects)
        {
            throw new RdapException($"Refusing the redirect from {current} to insecure {next}.")
            {
                StatusCode = (int)response.StatusCode,
                RequestUri = current,
            };
        }

        return next;
    }

    private static TimeSpan RetryDelay(HttpResponseMessage response)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter?.Delta is { } delta)
        {
            return delta < TimeSpan.Zero ? TimeSpan.Zero : delta;
        }

        if (retryAfter?.Date is { } date)
        {
            var wait = date - DateTimeOffset.UtcNow;
            return wait < TimeSpan.Zero ? TimeSpan.Zero : wait;
        }

        return TimeSpan.FromSeconds(1);
    }

    private async Task<string> ReadBodyAsync(HttpResponseMessage response, Uri uri, CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength > _options.MaxResponseBytes)
        {
            throw TooLarge(uri);
        }

        var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            using var buffer = new MemoryStream();
            var chunk = new byte[16 * 1024];
            int read;
            while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > _options.MaxResponseBytes)
                {
                    throw TooLarge(uri);
                }

                buffer.Write(chunk, 0, read);
            }

            var charset = response.Content.Headers.ContentType?.CharSet;
            var encoding = Encoding.UTF8;
            if (!string.IsNullOrEmpty(charset))
            {
                try
                {
                    encoding = Encoding.GetEncoding(charset.Trim('"'));
                }
                catch (ArgumentException)
                {
                    // Unknown charset: RDAP mandates UTF-8 anyway.
                }
            }

            return encoding.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
        }
    }

    private RdapException TooLarge(Uri uri) =>
        new($"The response from {uri} is larger than {_options.MaxResponseBytes} bytes.") { RequestUri = uri };

    private RdapTimeoutException TimeoutError(Uri uri, Exception inner) =>
        new($"The request to {uri} did not complete within {_options.Timeout.TotalSeconds:0.#} s.", inner) { RequestUri = uri };

    private static RdapException ErrorFor(int status, Uri uri, string body)
    {
        RdapErrorResponse? error = null;
        try
        {
            error = JsonSerializer.Deserialize(body, RdapJsonContext.Default.RdapErrorResponse);
        }
        catch (JsonException)
        {
            // Not an RDAP error document.
        }

        var detail = error?.Title ?? (error?.Description is { Count: > 0 } lines ? lines[0] : null);
        var message = $"{uri} answered HTTP {status}" + (string.IsNullOrWhiteSpace(detail) ? "." : $": {detail}");
        var description = error?.Description ?? [];
        return status == 404
            ? new RdapNotFoundException(message)
            {
                StatusCode = status,
                RequestUri = uri,
                ErrorCode = error?.ErrorCode,
                ErrorTitle = error?.Title,
                ErrorDescription = description,
            }
            : new RdapException(message)
            {
                StatusCode = status,
                RequestUri = uri,
                ErrorCode = error?.ErrorCode,
                ErrorTitle = error?.Title,
                ErrorDescription = description,
            };
    }

    private static Uri EnsureTrailingSlash(Uri uri) =>
        uri.AbsoluteUri.EndsWith('/') ? uri : new Uri(uri.AbsoluteUri + "/");
}
