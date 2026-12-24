using MediaRenamer.Providers.Tmdb;
using Microsoft.Extensions.Options;

namespace MediaRenamer.Tracker.Library;

/// <summary>The server's TMDB key, from <see cref="TrackerOptions.TmdbApiKey"/>.</summary>
public sealed class ServerTmdbCredentials(IOptions<TrackerOptions> options) : ITmdbCredentials
{
    public string? Key => string.IsNullOrWhiteSpace(options.Value.TmdbApiKey) ? null : options.Value.TmdbApiKey.Trim();
}
