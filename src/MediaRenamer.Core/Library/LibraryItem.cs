using MediaRenamer.Core.Metadata;

namespace MediaRenamer.Core.Library;

/// <summary>A renamed video (and its sidecars) to move into the library, with what decides its folder.</summary>
/// <param name="VideoPath">The file as it is now, with its new name.</param>
/// <param name="SidecarPaths">Its subtitles and .nfo files, also with their new names.</param>
/// <param name="FolderName">The show or movie folder as the template names it, without the [tmdbid-…] tag: "Breaking Bad (2008)".</param>
/// <param name="Title">Show or movie title, to recognise an existing folder named a little differently.</param>
/// <param name="SeasonFolderName">"Season 01"; null for movies, which go straight into their folder.</param>
/// <param name="Season">The season number, to recognise "Season 1", "Season 01" or "S01"; null for movies.</param>
public sealed record LibraryItem(
    string VideoPath,
    IReadOnlyList<string> SidecarPaths,
    LibraryKind Kind,
    int TmdbId,
    string Title,
    int? Year,
    string FolderName,
    string? SeasonFolderName = null,
    int? Season = null)
{
    /// <summary>For a show TMDB doesn't have: the TheTVDB or IMDb id its folder is tagged with; <see cref="TmdbId"/> is then 0.</summary>
    public FolderId? OtherFolderId { get; init; }

    /// <summary>
    /// For music: the album's title, to recognise an album folder named a little differently. A music item has the artist
    /// folder in <see cref="FolderName"/> (artist in <see cref="Title"/>) and the album folder in <see cref="SeasonFolderName"/>.
    /// </summary>
    public string? AlbumTitle { get; init; }
}
