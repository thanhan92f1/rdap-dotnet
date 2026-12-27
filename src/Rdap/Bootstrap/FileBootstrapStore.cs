using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Rdap.Serialization;

namespace Rdap.Bootstrap;

/// <summary>
/// Stores bootstrap files as JSON documents in a directory. Unreadable or
/// corrupt files are ignored and replaced on the next download.
/// </summary>
public sealed class FileBootstrapStore : IBootstrapStore
{
    private readonly string _directory;

    /// <summary>Creates a store in <paramref name="directory"/>; the directory is created on first save.</summary>
    /// <param name="directory">The cache directory.</param>
    public FileBootstrapStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = directory;
    }

    /// <summary>The cache directory.</summary>
    public string Directory => _directory;

    /// <inheritdoc/>
    public async ValueTask<BootstrapCacheEntry?> LoadAsync(Uri baseUri, BootstrapRegistryKind kind, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(baseUri);
        var path = PathFor(baseUri, kind);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var stream = File.OpenRead(path);
            await using (stream.ConfigureAwait(false))
            {
                return await JsonSerializer.DeserializeAsync(stream, RdapJsonContext.Default.BootstrapCacheEntry, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public async ValueTask SaveAsync(Uri baseUri, BootstrapRegistryKind kind, BootstrapCacheEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(baseUri);
        ArgumentNullException.ThrowIfNull(entry);
        System.IO.Directory.CreateDirectory(_directory);
        var path = PathFor(baseUri, kind);
        var temporary = path + "." + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture) + ".tmp";
        try
        {
            var stream = File.Create(temporary);
            await using (stream.ConfigureAwait(false))
            {
                await JsonSerializer.SerializeAsync(stream, entry, RdapJsonContext.Default.BootstrapCacheEntry, cancellationToken)
                    .ConfigureAwait(false);
            }

            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    private string PathFor(Uri baseUri, BootstrapRegistryKind kind)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(baseUri.AbsoluteUri));
        var name = Path.GetFileNameWithoutExtension(BootstrapRegistry.FileName(kind))
            + "-" + Convert.ToHexString(hash, 0, 6).ToLowerInvariant() + ".json";
        return Path.Combine(_directory, name);
    }
}
