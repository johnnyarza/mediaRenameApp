namespace MediaRenamer.Providers.Tmdb;

/// <summary>Where <see cref="TmdbClient"/> gets the user's key. Read on every request, so a new key works at once.</summary>
public interface ITmdbCredentials
{
    /// <summary>The API key (32 characters) or the API read access token (long, starts with "eyJ"); null if not entered.</summary>
    string? Key { get; }
}
