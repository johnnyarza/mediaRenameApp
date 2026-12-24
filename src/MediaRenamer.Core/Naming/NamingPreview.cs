using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Naming;

/// <summary>Example names for the live preview in Settings, built from fixed sample shows.</summary>
public static class NamingPreview
{
    private static readonly TemplateValues SampleEpisode = new()
    {
        Show = "Breaking Bad",
        Year = 2008,
        Season = 1,
        Episodes = [1],
        Absolute = 1,
        Title = "Pilot",
        Resolution = "1080p",
    };

    private static readonly TemplateValues SampleTwoEpisodes = new()
    {
        Show = "Friends",
        Year = 1994,
        Season = 1,
        Episodes = [16, 17],
        Absolute = 16,
        Title = "The One with Two Parts (1) & The One with Two Parts (2)",
        Resolution = "720p",
    };

    /// <summary>A title with a colon, so the preview shows what replaces it.</summary>
    private static readonly TemplateValues SampleMovie = new()
    {
        Title = "Mission: Impossible",
        Year = 1996,
        Resolution = "1080p",
    };

    private static readonly TemplateValues SampleTrack = new()
    {
        Artist = "Radiohead",
        AlbumArtist = "Radiohead",
        Album = "OK Computer",
        Year = 1997,
        Track = 2,
        Title = "Paranoid Android",
    };

    /// <summary>A track on the second disc of a compilation.</summary>
    private static readonly TemplateValues SampleDiscTrack = new()
    {
        Artist = "Daft Punk",
        AlbumArtist = "Various Artists",
        Album = "Now That's What I Call Music! 50",
        Year = 2001,
        Disc = 2,
        Track = 5,
        Title = "Digital Love",
    };

    /// <summary>Full library path of a sample track: "Radiohead\OK Computer (1997)\02 - Paranoid Android.flac".</summary>
    public static string Track(NamingSettings naming) => TrackPath(naming, SampleTrack);

    /// <summary>A track on the second disc of a compilation: "Various Artists\…\2-05 - Digital Love.mp3".</summary>
    public static string DiscTrack(NamingSettings naming) => TrackPath(naming, SampleDiscTrack, ".mp3");

    private static string TrackPath(NamingSettings naming, TemplateValues values, string extension = ".flac")
    {
        var (artist, album) = MediaNamer.MusicFolders(naming, values);
        return $@"{artist}\{album}\{MediaNamer.TrackFile(naming, values, extension)}";
    }

    /// <summary>Full library path of a sample episode: "Breaking Bad (2008) [tmdbid-1396]\Season 01\Breaking Bad - S01E01 - Pilot.mkv".</summary>
    public static string Episode(NamingSettings naming) => EpisodePath(naming, SampleEpisode, 1396);

    /// <summary>File name of a sample two-episode file: "Friends - S01E16-E17 - ….mkv".</summary>
    public static string TwoEpisodes(NamingSettings naming) => FileName(naming.EpisodeTemplate, SampleTwoEpisodes, naming) + ".mkv";

    /// <summary>Full library path of a sample movie: "Mission - Impossible (1996) [tmdbid-954]\Mission - Impossible (1996).mkv".</summary>
    public static string Movie(NamingSettings naming)
    {
        var name = FileName(naming.MovieTemplate, SampleMovie, naming);
        return $@"{MediaNamer.WithTmdbTag(name, 954)}\{name}.mkv";
    }

    private static string EpisodePath(NamingSettings naming, TemplateValues values, int tmdbId) =>
        $@"{MediaNamer.EpisodeFolder(naming, values, FolderId.Tmdb(tmdbId))}\{MediaNamer.EpisodeFile(naming, values, ".mkv")}";

    private static string FileName(string template, TemplateValues values, NamingSettings naming) =>
        MediaNamer.Render(template, values, naming);
}
