using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Naming;

/// <summary>Builds new file and folder names from the templates in Settings.</summary>
public static class MediaNamer
{
    /// <summary>Renders <paramref name="template"/> and makes the result safe as a Windows file or folder name (no extension).</summary>
    public static string Render(string template, TemplateValues values, NamingSettings naming) =>
        FileNameSanitizer.Sanitize(NameTemplate.Render(template, values, naming.MultiEpisodeStyle), naming.ColonReplacement);

    /// <summary>New name of an episode file, with <paramref name="extension"/> (".mkv") added.</summary>
    public static string EpisodeFile(NamingSettings naming, TemplateValues values, string extension) =>
        Render(naming.EpisodeTemplate, values, naming) + extension;

    /// <summary>New name of a movie file, with <paramref name="extension"/> added.</summary>
    public static string MovieFile(NamingSettings naming, TemplateValues values, string extension) =>
        Render(naming.MovieTemplate, values, naming) + extension;

    /// <summary>
    /// Where an episode goes in the library, relative to the library folder:
    /// "Breaking Bad (2008) [tmdbid-1396]\Season 01". The tag is added only to new folders, so this is the new-folder form.
    /// </summary>
    /// <param name="folderId">The show's TMDB id, or for a show TMDB doesn't have its TheTVDB or IMDb id (<see cref="ShowDetails.FolderId"/>).</param>
    public static string EpisodeFolder(NamingSettings naming, TemplateValues values, FolderId folderId) =>
        Path.Combine(WithTag(Render(naming.ShowFolderTemplate, values, naming), folderId), Render(naming.SeasonFolderTemplate, values, naming));

    /// <summary>Where a movie goes in the library: "Dune - Part Two (2024) [tmdbid-693134]".</summary>
    public static string MovieFolder(NamingSettings naming, TemplateValues values, int tmdbId) =>
        WithTmdbTag(Render(naming.MovieTemplate, values, naming), tmdbId);

    /// <summary>New name of a music file, with <paramref name="extension"/> (".flac") added.</summary>
    public static string TrackFile(NamingSettings naming, TemplateValues values, string extension) =>
        Render(naming.TrackTemplate, values, naming) + extension;

    /// <summary>
    /// Where a music file goes in the music library: "Artist\Album (Year)". Music folders get no id tag: Jellyfin reads
    /// the tags of the files.
    /// </summary>
    public static (string ArtistFolder, string AlbumFolder) MusicFolders(NamingSettings naming, TemplateValues values) =>
        (Render(naming.ArtistFolderTemplate, values, naming), Render(naming.AlbumFolderTemplate, values, naming));

    /// <summary>Adds the "[tmdbid-…]" tag that new show and movie folders get, so Jellyfin matches them exactly.</summary>
    public static string WithTmdbTag(string folderName, int tmdbId) => WithTag(folderName, FolderId.Tmdb(tmdbId));

    /// <summary>Adds an id tag to a new folder: "[tmdbid-…]", or "[tvdbid-…]" / "[imdbid-…]" for a show TMDB doesn't have.</summary>
    public static string WithTag(string folderName, FolderId id) => $"{folderName} {id.Tag}";

    /// <summary>The "{Title}" of a file holding one or more episodes: "Pilot", or "Part 1 &amp; Part 2".</summary>
    public static string EpisodeTitle(IEnumerable<EpisodeInfo> episodes) =>
        string.Join(" & ", episodes.Select(e => e.Title).Where(t => t.Length > 0).Distinct());
}
