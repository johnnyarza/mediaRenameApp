using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Music;
using MediaRenamer.Core.Parsing;
using MediaRenamer.Core.Planning;

namespace MediaRenamer.App.Features.Rename;

/// <summary>
/// Files that belong to the same show or movie, read from their names. Each group has its own match,
/// shown in its header and in the side panel.
/// </summary>
public sealed partial class RenameGroup : ObservableObject
{
    private static int _nextOrder;

    public RenameGroup(string key, GroupKind kind, string searchTitle, int? searchYear)
    {
        Key = key;
        Kind = kind;
        SearchTitle = searchTitle;
        SearchYear = searchYear;
        Order = Interlocked.Increment(ref _nextOrder);
    }

    /// <summary>"show:breaking bad", "movie:dune part two:2024": files with the same key join the group.</summary>
    public string Key { get; }

    public GroupKind Kind { get; }

    /// <summary>The title read from the file names, used to search TMDB.</summary>
    public string SearchTitle { get; }

    public int? SearchYear { get; }

    /// <summary>Groups are listed in the order they were added.</summary>
    public int Order { get; }

    public List<RenameRow> Rows { get; } = [];

    public bool HasAbsoluteNumbers => Rows.Any(r => r.Item.Parsed.Numbering == EpisodeNumbering.Absolute);

    /// <summary>
    /// Goes into the anime library: files with absolute numbers, a show TMDB lists as Japanese animation, or (Settings →
    /// Anime, <see cref="EastAsianIsAnime"/>) as Chinese, Korean or Taiwanese animation.
    /// </summary>
    public bool IsAnime => HasAbsoluteNumbers || Show?.IsAnime == true || (EastAsianIsAnime && Show?.IsEastAsianAnimation == true);

    /// <summary>Settings → Anime when the group was made: East Asian animation counts as anime.</summary>
    public bool EastAsianIsAnime { get; init; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMatching), nameof(NeedsMatch), nameof(IsFailed))]
    private GroupState _state = GroupState.Matching;

    /// <summary>Shown in the side panel: its card on the Rename screen has the accent outline.</summary>
    [ObservableProperty]
    private bool _isSelected;

    /// <summary>Why the group isn't matched, or what went wrong.</summary>
    [ObservableProperty]
    private string? _stateMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(KindLabel), nameof(Details), nameof(PosterUrl), nameof(IsShow), nameof(MatchKind), nameof(MatchedKind), nameof(PanelHeading), nameof(WebPage), nameof(HasWebPage), nameof(WebPageTip))]
    private ShowDetails? _show;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(KindLabel), nameof(Details), nameof(PosterUrl), nameof(IsShow), nameof(MatchKind), nameof(MatchedKind), nameof(PanelHeading), nameof(WebPage), nameof(HasWebPage), nameof(WebPageTip))]
    private MovieSummary? _movie;

    /// <summary>
    /// The files are this part of <see cref="Show"/> (an AniList sequel TMDB keeps as a season): their numbers count from
    /// its first episode. Null for the whole show.
    /// </summary>
    public ShowPart? Part { get; set; }

    /// <summary>For music: the album the tags describe.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(KindLabel), nameof(Details), nameof(PosterUrl), nameof(MatchedKind), nameof(PanelHeading), nameof(WebPage), nameof(HasWebPage), nameof(WebPageTip), nameof(Artist))]
    private AlbumInfo? _album;

    public bool IsAlbum => Kind == GroupKind.Album;

    /// <summary>For music matched on MusicBrainz: the album with its tracks, which the files are lined up with. Null when named from the tags.</summary>
    public AlbumRelease? Release { get; set; }

    /// <summary>For a song found by its title (one file): its track on <see cref="Release"/>, which the file gets.</summary>
    public ReleaseTrack? SongTrack { get; set; }

    /// <summary>Find the show and Edit episode are for videos; an album is named from its tags.</summary>
    public bool IsVideo => !IsAlbum;

    /// <summary>The album's artist, shown under its title.</summary>
    public string? Artist => Album?.Artist;

    /// <summary>How the match was made, for the side panel: automatically, by a guess, or by the user.</summary>
    [ObservableProperty]
    private string? _matchNote;

    /// <summary>The match was a guess: the side panel shows the note as a warning.</summary>
    [ObservableProperty]
    private bool _isGuess;

    [ObservableProperty]
    private bool _isExpanded = true;

    /// <summary>For anime with absolute numbers: convert to seasons or keep the numbers.</summary>
    [ObservableProperty]
    private ShowNumbering _numbering = ShowNumbering.ConvertToSeason;

    /// <summary>Where the files would go in the library: "Breaking Bad (2008) [tmdbid-1396]\Season 01".</summary>
    [ObservableProperty]
    private string? _libraryFolder;

    /// <summary>"3 files · all ready", "4 files · 1 to check".</summary>
    [ObservableProperty]
    private string _summary = string.Empty;

    /// <summary>Ticked when every file is included, unticked when none, and in between otherwise.</summary>
    [ObservableProperty]
    private bool? _isIncluded = true;

    public bool IsMatching => State == GroupState.Matching;

    public bool NeedsMatch => State is GroupState.NotMatched or GroupState.Failed;

    public bool IsFailed => State == GroupState.Failed;

    public bool IsShow => Show is not null;

    public MatchKind? MatchKind => Show is not null ? Core.Matching.MatchKind.Show : Movie is not null ? Core.Matching.MatchKind.Movie : null;

    public string Title => Show?.Name ?? Movie?.Title ?? Album?.Title
        ?? (SearchTitle.Length == 0 ? (IsAlbum ? "Unknown album" : "Unknown title") : SearchTitle);

    public int? Year => Show?.Year ?? Movie?.Year ?? Album?.Year ?? SearchYear;

    public string TitleWithYear => Year is { } year ? $"{Title} ({year})" : Title;

    public string KindLabel => IsAlbum ? "Album" : (Show, Movie) switch
    {
        (not null, _) => IsAnime ? "Anime" : "TV show",
        (_, not null) => "Movie",
        _ => Kind switch
        {
            GroupKind.Show => "TV show",
            GroupKind.Movie => "Movie",
            _ => "Not recognized",
        },
    };

    /// <summary>"5 seasons · 62 episodes" or "Movie · 2024".</summary>
    public string? Details => (Show, Movie, Album) switch
    {
        (_, _, { } album) => $"{album.Artist} · {Plural(Rows.Count, "track")}",
        ({ } show, _, _) => $"{Plural(show.SeasonCount, "season")} · {Plural(show.EpisodeCount, "episode")}",
        (_, { } movie, _) => movie.Year?.ToString(CultureInfo.InvariantCulture),
        _ => null,
    };

    /// <summary>What the group turned out to be: the match decides, else what the file names suggest.</summary>
    public GroupKind MatchedKind => IsAlbum ? GroupKind.Album : (Show, Movie) switch
    {
        (not null, _) => GroupKind.Show,
        (_, not null) => GroupKind.Movie,
        _ => Kind,
    };

    /// <summary>Heading of the side panel.</summary>
    public string PanelHeading => MatchedKind switch
    {
        GroupKind.Movie => "MATCHED MOVIE",
        GroupKind.Album => "ALBUM",
        _ => "MATCHED SHOW",
    };

    public Uri? PosterUrl => Show?.PosterUrl ?? Movie?.PosterUrl ?? Album?.CoverUrl;

    /// <summary>The match's web page, opened by clicking the poster; null when there is none (an album named from its tags).</summary>
    public MatchPage? WebPage => MatchPage.For(Show, Part, Movie, Album is null ? null : Release);

    public bool HasWebPage => WebPage is not null;

    /// <summary>"Open on TMDB".</summary>
    public string? WebPageTip => WebPage is { } page ? $"Open on {page.Site}" : null;

    partial void OnIsIncludedChanged(bool? value)
    {
        if (value is { } include && !_updatingInclusion)
        {
            foreach (var row in Rows)
            {
                row.IsIncluded = include;
            }
        }
    }

    private bool _updatingInclusion;

    /// <summary>Recounts the rows for the header text and the group checkbox.</summary>
    public void RefreshSummary()
    {
        OnPropertyChanged(nameof(TitleWithYear));
        OnPropertyChanged(nameof(KindLabel));
        OnPropertyChanged(nameof(Details));

        _updatingInclusion = true;
        var included = Rows.Count(r => r.IsIncluded);
        IsIncluded = included == Rows.Count ? true : included == 0 ? false : null;
        _updatingInclusion = false;

        var files = Plural(Rows.Count, IsAlbum ? "track" : "file");
        if (State == GroupState.Matching)
        {
            Summary = $"{files} · {(IsAlbum ? "reading tags…" : "looking up…")}";
            return;
        }

        var problems = new List<string>();
        AddCount(problems, Rows.Count(r => r.Status == RenameStatus.Conflict), "conflict", "conflicts");
        AddCount(problems, Rows.Count(r => r.Status == RenameStatus.Check), "to check", "to check");
        AddCount(problems, Rows.Count(r => r.Status == RenameStatus.NoMatch), "no match", "no match");
        Summary = problems.Count == 0
            ? $"{files} · {(Rows.Count == 1 ? "ready" : "all ready")}"
            : $"{files} · {string.Join(" · ", problems)}";
    }

    private static void AddCount(List<string> parts, int count, string one, string many)
    {
        if (count > 0)
        {
            parts.Add($"{count} {(count == 1 ? one : many)}");
        }
    }

    private static string Plural(int count, string noun) => $"{count} {noun}{(count == 1 ? "" : "s")}";

    /// <summary>Start of the key of a show group; the rest is the title key.</summary>
    public const string ShowKeyPrefix = "show:";

    /// <summary>The group a file belongs to: its album for music, else by what its name looks like.</summary>
    public static (string Key, GroupKind Kind) KeyFor(FileItem item) =>
        item.Music is { } tags ? (AlbumGrouping.KeyFor(item.FullPath, tags), GroupKind.Album) : KeyFor(item.Parsed);

    /// <summary>The group a video belongs to, by what its name looks like.</summary>
    public static (string Key, GroupKind Kind) KeyFor(ParsedName parsed) => parsed.Kind switch
    {
        MediaKind.Episode => (ShowKeyPrefix + TitleKey.Of(parsed.Title), GroupKind.Show),
        MediaKind.Movie => ($"movie:{TitleKey.Of(parsed.Title)}:{parsed.Year}", GroupKind.Movie),
        _ => ("unknown:" + TitleKey.Of(parsed.Title), GroupKind.Unknown),
    };
}
