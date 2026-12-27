using Rdap.Bootstrap;

namespace Rdap;

/// <summary>
/// Settings for <see cref="RdapClient"/>.
/// </summary>
public sealed class RdapClientOptions
{
    /// <summary>Where the bootstrap registries are downloaded from; IANA by default.</summary>
    public Uri BootstrapBaseUri { get; set; } = RdapBootstrap.IanaBaseUri;

    /// <summary>
    /// A fixed RDAP base URL (for example <c>https://rdap.example.net/</c>) to send
    /// every query to, skipping bootstrap. <see langword="null"/> by default.
    /// </summary>
    public Uri? ServiceBaseUri { get; set; }

    /// <summary>Timeout of each HTTP request, including reading the body. 30 seconds by default.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Maximum number of redirects followed per query (RFC 7480, section 5.2). 5 by default.</summary>
    public int MaxRedirects { get; set; } = 5;

    /// <summary>How often a query is retried after <c>429 Too Many Requests</c>. 2 by default.</summary>
    public int MaxRateLimitRetries { get; set; } = 2;

    /// <summary>
    /// The longest <c>Retry-After</c> delay the client waits for; longer requests fail
    /// immediately with <see cref="RdapRateLimitedException"/>. 30 seconds by default.
    /// </summary>
    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Whether a redirect from HTTPS to plain HTTP is followed. <see langword="false"/> by default.</summary>
    public bool AllowInsecureRedirects { get; set; }

    /// <summary>Responses larger than this many bytes are rejected. 16 MiB by default.</summary>
    public long MaxResponseBytes { get; set; } = 16L * 1024 * 1024;

    internal void Validate(string parameterName)
    {
        if (BootstrapBaseUri is not { IsAbsoluteUri: true })
        {
            throw new ArgumentException("BootstrapBaseUri must be an absolute URI.", parameterName);
        }

        if (ServiceBaseUri is { IsAbsoluteUri: false })
        {
            throw new ArgumentException("ServiceBaseUri must be an absolute URI.", parameterName);
        }

        if (Timeout <= TimeSpan.Zero && Timeout != System.Threading.Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentException("Timeout must be positive.", parameterName);
        }

        if (MaxRedirects < 0 || MaxRateLimitRetries < 0 || MaxRetryDelay < TimeSpan.Zero || MaxResponseBytes <= 0)
        {
            throw new ArgumentException("Limits must not be negative.", parameterName);
        }
    }
}
