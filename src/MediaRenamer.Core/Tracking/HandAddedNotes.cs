using MediaRenamer.Core.Library;

namespace MediaRenamer.Core.Tracking;

/// <summary>
/// The Move dialog's notes about shows and movies the user added by hand on the tracker: their files are on the way, so
/// the tracker will join them to what it already has. One note per show or movie, in the order of the files.
/// </summary>
public static class HandAddedNotes
{
    public static IReadOnlyList<string> For(IEnumerable<LibraryItem> items, IEnumerable<SeriesSummary> series, IEnumerable<MovieItem> movies)
    {
        var shows = series.Where(s => s.AddedByHand && s.TmdbId is not null).ToDictionary(s => s.TmdbId!.Value);
        var films = movies.Where(m => m.AddedByHand && m.TmdbId is not null).ToDictionary(m => m.TmdbId!.Value);
        var notes = new List<string>();
        foreach (var item in items.DistinctBy(i => (i.Kind == LibraryKind.Movies, i.TmdbId)))
        {
            var name = item.Year is { } year ? $"{item.Title} ({year})" : item.Title;
            if (item.Kind == LibraryKind.Movies && films.TryGetValue(item.TmdbId, out var movie))
            {
                notes.Add(movie.Watched
                    ? $"{name} is already on your tracker (added by hand, watched). These files will be joined to it, and your tick will be sent to Jellyfin."
                    : $"{name} is already on your tracker (added by hand). These files will be joined to it.");
            }
            else if (item.Kind != LibraryKind.Movies && shows.TryGetValue(item.TmdbId, out var show))
            {
                notes.Add(show.Watched > 0
                    ? $"{name} is already on your tracker (added by hand, {show.Watched} of {show.Aired} watched). These files will be joined to it, and your ticks will be sent to Jellyfin."
                    : $"{name} is already on your tracker (added by hand, none watched yet). These files will be joined to it.");
            }
        }

        return notes;
    }
}
