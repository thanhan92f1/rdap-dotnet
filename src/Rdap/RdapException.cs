namespace Rdap;

/// <summary>
/// An RDAP query failed: transport error, unexpected HTTP status, invalid
/// response or an RDAP error response (RFC 9083, section 6).
/// </summary>
public class RdapException : Exception
{
    private IReadOnlyList<string> _errorDescription = [];

    /// <summary>Creates an exception.</summary>
    public RdapException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    /// <param name="message">The message.</param>
    public RdapException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and an inner exception.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public RdapException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>The HTTP status code, when a response was received.</summary>
    public int? StatusCode { get; init; }

    /// <summary>The URL of the failing request.</summary>
    public Uri? RequestUri { get; init; }

    /// <summary>The <c>errorCode</c> member of an RDAP error response.</summary>
    public int? ErrorCode { get; init; }

    /// <summary>The <c>title</c> member of an RDAP error response.</summary>
    public string? ErrorTitle { get; init; }

    /// <summary>The <c>description</c> member of an RDAP error response.</summary>
    public IReadOnlyList<string> ErrorDescription { get => _errorDescription; init => _errorDescription = value ?? []; }
}

/// <summary>
/// The server answered 404: the object does not exist (or is not served by
/// this registry).
/// </summary>
public sealed class RdapNotFoundException : RdapException
{
    /// <summary>Creates an exception.</summary>
    public RdapNotFoundException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    /// <param name="message">The message.</param>
    public RdapNotFoundException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and an inner exception.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public RdapNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// The server answered 429 Too Many Requests and the retry budget is exhausted
/// or the requested delay is longer than allowed.
/// </summary>
public sealed class RdapRateLimitedException : RdapException
{
    /// <summary>Creates an exception.</summary>
    public RdapRateLimitedException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    /// <param name="message">The message.</param>
    public RdapRateLimitedException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and an inner exception.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public RdapRateLimitedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>The delay requested by the server's <c>Retry-After</c> header, if any.</summary>
    public TimeSpan? RetryAfter { get; init; }
}

/// <summary>
/// The request did not complete within <see cref="RdapClientOptions.Timeout"/>.
/// </summary>
public sealed class RdapTimeoutException : RdapException
{
    /// <summary>Creates an exception.</summary>
    public RdapTimeoutException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    /// <param name="message">The message.</param>
    public RdapTimeoutException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and an inner exception.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public RdapTimeoutException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// No RDAP service is known for the query, or the bootstrap registry could
/// not be downloaded or parsed.
/// </summary>
public sealed class RdapBootstrapException : RdapException
{
    /// <summary>Creates an exception.</summary>
    public RdapBootstrapException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    /// <param name="message">The message.</param>
    public RdapBootstrapException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and an inner exception.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public RdapBootstrapException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
