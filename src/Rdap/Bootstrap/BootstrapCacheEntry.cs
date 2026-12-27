namespace Rdap.Bootstrap;

/// <summary>
/// A downloaded bootstrap file together with its HTTP validators and expiry.
/// </summary>
/// <param name="Json">The file content.</param>
/// <param name="ETag">The <c>ETag</c> response header, used for conditional requests.</param>
/// <param name="LastModified">The <c>Last-Modified</c> response header.</param>
/// <param name="ExpiresAt">When the entry must be revalidated.</param>
public sealed record BootstrapCacheEntry(string Json, string? ETag, DateTimeOffset? LastModified, DateTimeOffset ExpiresAt);
