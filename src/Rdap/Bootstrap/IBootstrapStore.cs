namespace Rdap.Bootstrap;

/// <summary>
/// Persists bootstrap files between process runs (for example on disk), so a
/// command-line tool does not download them on every invocation.
/// </summary>
public interface IBootstrapStore
{
    /// <summary>Loads a stored entry, or returns <see langword="null"/> when there is none or it is unreadable.</summary>
    /// <param name="baseUri">The bootstrap base URI the file was downloaded from.</param>
    /// <param name="kind">The registry.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The entry or <see langword="null"/>.</returns>
    ValueTask<BootstrapCacheEntry?> LoadAsync(Uri baseUri, BootstrapRegistryKind kind, CancellationToken cancellationToken);

    /// <summary>Stores an entry, replacing any previous one.</summary>
    /// <param name="baseUri">The bootstrap base URI the file was downloaded from.</param>
    /// <param name="kind">The registry.</param>
    /// <param name="entry">The entry.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the entry is stored.</returns>
    ValueTask SaveAsync(Uri baseUri, BootstrapRegistryKind kind, BootstrapCacheEntry entry, CancellationToken cancellationToken);
}
