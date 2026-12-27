using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;

namespace Rdap.Bootstrap;

/// <summary>
/// Downloads and caches the IANA RDAP bootstrap registries (RFC 9224).
/// </summary>
/// <remarks>
/// <para>
/// Files are kept in memory and, optionally, in an <see cref="IBootstrapStore"/>.
/// Expiry comes from the <c>Cache-Control: max-age</c> or <c>Expires</c>
/// headers, falling back to <see cref="DefaultLifetime"/>. Expired files are
/// revalidated with <c>If-None-Match</c> / <c>If-Modified-Since</c>; when the
/// refresh fails, the stale copy keeps being used.
/// </para>
/// <para>
/// The class owns no <see cref="HttpClient"/>: the client passes its own, so a
/// single instance (for example <see cref="Shared"/> or a DI singleton) can
/// serve any number of <see cref="RdapClient"/> instances. It is thread-safe.
/// </para>
/// </remarks>
public sealed class RdapBootstrap
{
    /// <summary>The IANA bootstrap location, <c>https://data.iana.org/rdap/</c>.</summary>
    public static readonly Uri IanaBaseUri = new("https://data.iana.org/rdap/");

    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<(string BaseUri, BootstrapRegistryKind Kind), CacheSlot> _slots = new();
    private readonly IBootstrapStore? _store;
    private readonly TimeProvider _time;

    /// <summary>Creates a bootstrap cache.</summary>
    /// <param name="store">Optional persistent store, e.g. a <see cref="FileBootstrapStore"/>.</param>
    /// <param name="timeProvider">Clock used for expiry; <see cref="TimeProvider.System"/> by default.</param>
    /// <param name="defaultLifetime">Lifetime when the server sends no caching headers; 24 hours by default.</param>
    public RdapBootstrap(IBootstrapStore? store = null, TimeProvider? timeProvider = null, TimeSpan? defaultLifetime = null)
    {
        if (defaultLifetime is { } lifetime && lifetime <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(defaultLifetime), lifetime, "The lifetime must be positive.");
        }

        _store = store;
        _time = timeProvider ?? TimeProvider.System;
        DefaultLifetime = defaultLifetime ?? TimeSpan.FromHours(24);
    }

    /// <summary>A process-wide in-memory cache used when no instance is passed to <see cref="RdapClient"/>.</summary>
    public static RdapBootstrap Shared { get; } = new();

    /// <summary>Lifetime of a file whose response carried no caching headers.</summary>
    public TimeSpan DefaultLifetime { get; }

    /// <summary>Drops every in-memory entry (the persistent store is left alone).</summary>
    public void Clear() => _slots.Clear();

    internal async Task<BootstrapRegistry> GetRegistryAsync(
        HttpClient httpClient,
        Uri baseUri,
        BootstrapRegistryKind kind,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var slot = _slots.GetOrAdd((baseUri.AbsoluteUri, kind), static _ => new CacheSlot());
        Task<CachedRegistry> pending;
        lock (slot)
        {
            var current = slot.Value;
            if (current is not null && _time.GetUtcNow() < current.Entry.ExpiresAt)
            {
                return current.Registry;
            }

            // Single flight: concurrent callers share one refresh. The refresh is
            // bounded by the timeout, not by any one caller's cancellation token.
            if (slot.Pending is null || slot.Pending.IsCompleted)
            {
                slot.Pending = RefreshAsync(slot, httpClient, baseUri, kind, timeout);
            }

            pending = slot.Pending;
        }

        var refreshed = await pending.WaitAsync(cancellationToken).ConfigureAwait(false);
        return refreshed.Registry;
    }

    private async Task<CachedRegistry> RefreshAsync(
        CacheSlot slot,
        HttpClient httpClient,
        Uri baseUri,
        BootstrapRegistryKind kind,
        TimeSpan timeout)
    {
        await Task.Yield();
        using var timeoutSource = new CancellationTokenSource(timeout);
        CachedRegistry? current;
        lock (slot)
        {
            current = slot.Value;
        }

        if (current is null && _store is not null)
        {
            var stored = await _store.LoadAsync(baseUri, kind, timeoutSource.Token).ConfigureAwait(false);
            if (stored is not null && TryParse(kind, stored.Json, out var storedRegistry))
            {
                current = new CachedRegistry(stored, storedRegistry);
                if (_time.GetUtcNow() < stored.ExpiresAt)
                {
                    lock (slot)
                    {
                        slot.Value = current;
                    }

                    return current;
                }
            }
        }

        var refreshed = await DownloadAsync(httpClient, baseUri, kind, current, timeoutSource.Token).ConfigureAwait(false);
        lock (slot)
        {
            slot.Value = refreshed;
        }

        return refreshed;
    }

    private async Task<CachedRegistry> DownloadAsync(
        HttpClient httpClient,
        Uri baseUri,
        BootstrapRegistryKind kind,
        CachedRegistry? current,
        CancellationToken cancellationToken)
    {
        var uri = new Uri(baseUri, BootstrapRegistry.FileName(kind));
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (current?.Entry.ETag is { } etag && EntityTagHeaderValue.TryParse(etag, out var parsedTag))
        {
            request.Headers.IfNoneMatch.Add(parsedTag);
        }

        if (current?.Entry.LastModified is { } lastModified)
        {
            request.Headers.IfModifiedSince = lastModified;
        }

        try
        {
            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotModified && current is not null)
            {
                var revalidated = current.Entry with { ExpiresAt = ExpiryOf(response) };
                await SaveAsync(baseUri, kind, revalidated, cancellationToken).ConfigureAwait(false);
                return new CachedRegistry(revalidated, current.Registry);
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new RdapBootstrapException(
                    $"Downloading {uri} failed with HTTP {(int)response.StatusCode}.")
                {
                    StatusCode = (int)response.StatusCode,
                    RequestUri = uri,
                };
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var registry = BootstrapRegistry.Parse(kind, json);
            var entry = new BootstrapCacheEntry(
                json,
                response.Headers.ETag?.ToString(),
                response.Content.Headers.LastModified,
                ExpiryOf(response));
            await SaveAsync(baseUri, kind, entry, cancellationToken).ConfigureAwait(false);
            return new CachedRegistry(entry, registry);
        }
        catch (Exception ex) when (current is not null && ex is HttpRequestException or RdapBootstrapException or OperationCanceledException)
        {
            // Keep serving the stale copy and try again a little later.
            return current with { Entry = current.Entry with { ExpiresAt = _time.GetUtcNow() + RetryAfterFailure } };
        }
        catch (HttpRequestException ex)
        {
            throw new RdapBootstrapException($"Downloading {uri} failed: {ex.Message}", ex) { RequestUri = uri };
        }
        catch (OperationCanceledException ex)
        {
            throw new RdapBootstrapException($"Downloading {uri} timed out.", ex) { RequestUri = uri };
        }
    }

    private async ValueTask SaveAsync(Uri baseUri, BootstrapRegistryKind kind, BootstrapCacheEntry entry, CancellationToken cancellationToken)
    {
        if (_store is null)
        {
            return;
        }

        try
        {
            await _store.SaveAsync(baseUri, kind, entry, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A read-only or full cache directory must not break lookups.
        }
    }

    private DateTimeOffset ExpiryOf(HttpResponseMessage response)
    {
        var now = _time.GetUtcNow();
        if (response.Headers.CacheControl is { } cacheControl)
        {
            if (cacheControl.NoCache || cacheControl.NoStore)
            {
                return now;
            }

            if (cacheControl.MaxAge is { } maxAge)
            {
                return now + maxAge;
            }
        }

        if (response.Content.Headers.Expires is { } expires && expires > now)
        {
            return expires;
        }

        return now + DefaultLifetime;
    }

    private static bool TryParse(BootstrapRegistryKind kind, string json, out BootstrapRegistry registry)
    {
        try
        {
            registry = BootstrapRegistry.Parse(kind, json);
            return true;
        }
        catch (RdapBootstrapException)
        {
            registry = null!;
            return false;
        }
    }

    private sealed record CachedRegistry(BootstrapCacheEntry Entry, BootstrapRegistry Registry);

    private sealed class CacheSlot
    {
        public Task<CachedRegistry>? Pending { get; set; }

        public CachedRegistry? Value { get; set; }
    }
}
