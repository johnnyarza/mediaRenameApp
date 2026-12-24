using MediaRenamer.Core.Naming;

namespace MediaRenamer.Core.Settings;

/// <summary>
/// How renamed files and new library folders are named. The defaults are the Jellyfin preset.
/// Tokens are listed in <see cref="TemplateTokens"/>.
/// </summary>
public sealed record NamingSettings
{
    public NamingPreset Preset { get; init; } = NamingPreset.Jellyfin;

    /// <summary>Episode file name without the extension: "Breaking Bad - S01E01 - Pilot".</summary>
    public string EpisodeTemplate { get; init; } = NamingPresets.Jellyfin.EpisodeTemplate;

    /// <summary>Show folder created in the library: "Breaking Bad (2008)". A [tmdbid-…] tag is added to new folders.</summary>
    public string ShowFolderTemplate { get; init; } = NamingPresets.Jellyfin.ShowFolderTemplate;

    /// <summary>Season folder inside the show folder: "Season 01".</summary>
    public string SeasonFolderTemplate { get; init; } = NamingPresets.Jellyfin.SeasonFolderTemplate;

    /// <summary>Movie file name without the extension, also used for the movie's folder: "Inception (2010)".</summary>
    public string MovieTemplate { get; init; } = NamingPresets.Jellyfin.MovieTemplate;

    /// <summary>Music file name without the extension: "05 - Title", "2-05 - Title" on an album of more than one disc.</summary>
    public string TrackTemplate { get; init; } = DefaultTrackTemplate;

    /// <summary>Artist folder in the music library: "Radiohead"; compilations go under "Various Artists".</summary>
    public string ArtistFolderTemplate { get; init; } = DefaultArtistFolderTemplate;

    /// <summary>Album folder inside the artist folder: "OK Computer (1997)".</summary>
    public string AlbumFolderTemplate { get; init; } = DefaultAlbumFolderTemplate;

    public const string DefaultTrackTemplate = "{Disc}-{Track:00} - {Title}";

    public const string DefaultArtistFolderTemplate = "{AlbumArtist}";

    public const string DefaultAlbumFolderTemplate = "{Album} ({Year})";

    public MultiEpisodeStyle MultiEpisodeStyle { get; init; } = MultiEpisodeStyle.Range;

    /// <summary>What replaces ":" (not allowed in Windows names): "Mission: Impossible" → "Mission - Impossible".</summary>
    public string ColonReplacement { get; init; } = " -";
}
