namespace MediaRenamer.Core.Naming;

/// <summary>The tokens templates can use, such as {Show} and {Season:00}.</summary>
public static class TemplateTokens
{
    public const string Show = "Show";
    public const string Year = "Year";
    public const string Season = "Season";
    public const string Episode = "Episode";
    public const string Absolute = "Absolute";
    public const string Title = "Title";
    public const string Resolution = "Resolution";
    public const string Artist = "Artist";
    public const string AlbumArtist = "AlbumArtist";
    public const string Album = "Album";
    public const string Disc = "Disc";
    public const string Track = "Track";

    /// <summary>Tokens with a number, which accept a zero-padding format: {Season:00} gives "01".</summary>
    public static IReadOnlySet<string> Numeric { get; } =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Year, Season, Episode, Absolute, Disc, Track };

    /// <summary>Tokens offered as "Insert" chips for episode names, in display order.</summary>
    public static IReadOnlyList<string> EpisodeChips { get; } =
        ["{Show}", "{Year}", "{Season:00}", "{Episode:00}", "{Absolute:000}", "{Title}", "{Resolution}"];

    /// <summary>Tokens offered as "Insert" chips for music file names, in display order.</summary>
    public static IReadOnlyList<string> TrackChips { get; } =
        ["{Disc}", "{Track:00}", "{Title}", "{Artist}", "{AlbumArtist}", "{Album}", "{Year}"];

    /// <summary>Tokens a template of <paramref name="kind"/> may use.</summary>
    public static IReadOnlySet<string> AllowedIn(TemplateKind kind) => kind switch
    {
        TemplateKind.Episode => Set(Show, Year, Season, Episode, Absolute, Title, Resolution),
        TemplateKind.ShowFolder => Set(Show, Year),
        TemplateKind.SeasonFolder => Set(Season),
        TemplateKind.Movie => Set(Title, Year, Resolution),
        TemplateKind.Track => Set(Disc, Track, Title, Artist, AlbumArtist, Album, Year),
        TemplateKind.ArtistFolder => Set(AlbumArtist),
        TemplateKind.AlbumFolder => Set(Album, Year, AlbumArtist),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>
    /// At least one of these must appear, or every file would get the same name
    /// (an episode template without {Episode} or {Absolute}, for example).
    /// </summary>
    public static IReadOnlyList<string> OneRequiredIn(TemplateKind kind) => kind switch
    {
        TemplateKind.Episode => [Episode, Absolute],
        TemplateKind.ShowFolder => [Show],
        TemplateKind.SeasonFolder => [Season],
        TemplateKind.Movie => [Title],
        TemplateKind.Track => [Track, Title],
        TemplateKind.ArtistFolder => [AlbumArtist],
        TemplateKind.AlbumFolder => [Album],
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static HashSet<string> Set(params string[] tokens) => new(tokens, StringComparer.OrdinalIgnoreCase);
}
