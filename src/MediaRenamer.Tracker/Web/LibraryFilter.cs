namespace MediaRenamer.Tracker.Web;

/// <summary>The Library page's filter pills, sort and search.</summary>
/// <param name="Kind">Null for all, else "TV", "Anime" or "Movie".</param>
public sealed record LibraryFilter(
    string? Kind = null,
    bool HasMissing = false,
    bool Airing = false,
    bool NotFinished = false,
    bool AddedByHand = false,
    LibrarySort Sort = LibrarySort.Title,
    string? Search = null)
{
    public IReadOnlyList<LibraryCard> Apply(IEnumerable<LibraryCard> cards)
    {
        var search = Search?.Trim();
        var shown = cards
            .Where(c => Kind is null || c.Kind == Kind)
            .Where(c => !HasMissing || c.HasMissing)
            .Where(c => !Airing || c.IsAiring)
            .Where(c => !NotFinished || c.NotFinished)
            .Where(c => !AddedByHand || c.AddedByHand)
            .Where(c => string.IsNullOrEmpty(search) || c.Title.Contains(search, StringComparison.CurrentCultureIgnoreCase));
        var sorted = Sort switch
        {
            LibrarySort.NextEpisode => shown.OrderBy(c => c.NextAirDate ?? DateOnly.MaxValue),
            LibrarySort.Missing => shown.OrderByDescending(c => c.Missing),
            _ => shown.OrderBy(_ => 0),
        };
        return [.. sorted.ThenBy(c => c.Title, StringComparer.CurrentCultureIgnoreCase).ThenBy(c => c.Year)];
    }
}
