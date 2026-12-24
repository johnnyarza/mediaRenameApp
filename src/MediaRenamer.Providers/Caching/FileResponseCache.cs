using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace MediaRenamer.Providers.Caching;

/// <summary>
/// Saves each response as a file in <paramref name="directory"/> (one file per request).
/// The first line of a file is the time it was saved; the rest is the response.
/// </summary>
/// <param name="maxAge">How long a response stays valid (7 days for TMDB).</param>
/// <param name="timeProvider">Clock, replaceable in tests.</param>
public sealed class FileResponseCache(string directory, TimeSpan maxAge, TimeProvider timeProvider) : IResponseCache
{
    public async Task<string?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            var text = await File.ReadAllTextAsync(PathFor(key), cancellationToken);

            var newline = text.IndexOf('\n');
            if (newline < 0 || !DateTimeOffset.TryParse(text[..newline], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var savedAt))
            {
                return null;
            }

            return timeProvider.GetUtcNow() - savedAt > maxAge ? null : text[(newline + 1)..];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Includes "file not found": nothing cached yet.
            return null;
        }
    }

    public async Task SetAsync(string key, string content, CancellationToken cancellationToken = default)
    {
        var path = PathFor(key);
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";

        try
        {
            Directory.CreateDirectory(directory);
            var savedAt = timeProvider.GetUtcNow().ToString("O", CultureInfo.InvariantCulture);
            await File.WriteAllTextAsync(temporaryPath, savedAt + "\n" + content, cancellationToken);
            File.Move(temporaryPath, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The cache is only an optimization: if it can't be written, the next request downloads again.
            TryDelete(temporaryPath);
        }
    }

    /// <summary>Total size of the saved responses, in bytes (0 when the folder doesn't exist yet).</summary>
    public long GetSize()
    {
        try
        {
            return Directory.Exists(directory)
                ? new DirectoryInfo(directory).EnumerateFiles("*.json").Sum(f => f.Length)
                : 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    /// <summary>Deletes every saved response, so the next requests download fresh data.</summary>
    public void Clear()
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(directory, "*.json"))
        {
            TryDelete(file);
        }
    }

    /// <summary>File name from a hash of the key, so any request text makes a valid, fixed-length name.</summary>
    private string PathFor(string key)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return Path.Combine(directory, Convert.ToHexStringLower(hash) + ".json");
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
