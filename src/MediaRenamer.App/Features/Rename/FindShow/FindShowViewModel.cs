using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;

namespace MediaRenamer.App.Features.Rename.FindShow;

/// <summary>
/// The Find the show dialog: search TMDB (or TVmaze, AniList) for a show or movie and pick one for a group of files.
/// A pick from another source is looked up on TMDB afterwards (<see cref="OtherSourceMatcher.ResolveShowAsync"/>).
/// </summary>
public sealed partial class FindShowViewModel : ObservableObject
{
    private const string Tmdb = "TMDB";

    private readonly IMetadataProvider _provider;
    private readonly IReadOnlyList<IOtherSource> _sources;
    private readonly string _fileTitle;
    private readonly int? _fileYear;
    private int _searchVersion;

    public FindShowViewModel(IMetadataProvider provider, IEnumerable<IOtherSource> sources, string query, int? year, bool searchMovies, string example)
    {
        _provider = provider;
        _sources = [.. sources];
        Sources = [Tmdb, .. _sources.Select(s => s.Name)];
        _fileTitle = query;
        _fileYear = year;
        _query = query;
        _searchMovies = searchMovies;
        Example = example;
        RememberLabel = query.Length == 0
            ? "Remember this choice"
            : $"Always use this for files named \"{query}\"";
    }

    /// <summary>One of the group's file names, so the user sees what is being matched.</summary>
    public string Example { get; }

    public string RememberLabel { get; }

    /// <summary>"TMDB", then the other sources: TMDB is the one the library and the tracker use.</summary>
    public IReadOnlyList<string> Sources { get; }

    public ObservableCollection<SearchResult> Results { get; } = [];

    [ObservableProperty]
    private string _query;

    /// <summary>False searches TV shows (and anime), true searches movies.</summary>
    [ObservableProperty]
    private bool _searchMovies;

    /// <summary>Where to search: "TMDB" or the name of another source.</summary>
    [ObservableProperty]
    private string _source = Tmdb;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    private SearchResult? _selected;

    [ObservableProperty]
    private string? _resultText;

    [ObservableProperty]
    private bool _remember = true;

    public bool HasSelection => Selected is not null;

    partial void OnSearchMoviesChanged(bool value) => SearchCommand.Execute(null);

    partial void OnSourceChanged(string value) => SearchCommand.Execute(null);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SearchAsync(CancellationToken cancellationToken)
    {
        var query = Query.Trim();
        var version = ++_searchVersion;
        Results.Clear();
        Selected = null;
        if (query.Length == 0)
        {
            ResultText = "Type a show or movie name.";
            return;
        }

        ResultText = "Searching…";
        try
        {
            // The year from the file names only narrows the search while the query is unchanged.
            var year = query == _fileTitle ? _fileYear : null;
            var found = await FindAsync(query, year, cancellationToken);

            if (version != _searchVersion)
            {
                return; // A newer search has started; its results win.
            }

            var best = MatchPicker.Pick(query, year, [.. found.Select(r => new MatchCandidate(r.Id, r.Name, r.Year, r.OriginalName))]);
            foreach (var result in found)
            {
                Results.Add(result with { IsBestMatch = best?.IsSure == true && best.Candidate.Id == result.Id });
            }

            Selected = Results.FirstOrDefault(r => r.Id == best?.Candidate.Id) ?? Results.FirstOrDefault();
            ResultText = Results.Count switch
            {
                0 when SearchMovies && _sources.FirstOrDefault(s => s.Name == Source) is { IsForAnime: false } =>
                    $"{Source} lists TV shows only. Search TMDB or AniList for movies.",
                0 => $"Nothing found for \"{query}\" on {Source}. Try a shorter name, the original title, or another source.",
                1 => "1 result",
                var n => $"{n} results",
            };
        }
        catch (MetadataException ex)
        {
            ResultText = ex.Message;
        }
        catch (OperationCanceledException)
        {
            // Dialog closed.
        }
    }

    private async Task<List<SearchResult>> FindAsync(string query, int? year, CancellationToken cancellationToken)
    {
        if (_sources.FirstOrDefault(s => s.Name == Source) is { } source)
        {
            var kind = SearchMovies ? MatchKind.Movie : MatchKind.Show;
            return [.. (await source.SearchAsync(query, kind, cancellationToken)).Select(l => SearchResult.From(l, source.Name, kind))];
        }

        return SearchMovies
            ? [.. (await _provider.SearchMoviesAsync(query, year, cancellationToken)).Select(SearchResult.From)]
            : [.. (await _provider.SearchShowsAsync(query, year, cancellationToken)).Select(SearchResult.From)];
    }
}
