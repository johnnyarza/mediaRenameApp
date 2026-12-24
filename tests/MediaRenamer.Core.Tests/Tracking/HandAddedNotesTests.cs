using MediaRenamer.Core.Library;
using MediaRenamer.Core.Tracking;

namespace MediaRenamer.Core.Tests.Tracking;

public sealed class HandAddedNotesTests
{
    [Fact]
    public void One_note_per_show_or_movie_added_by_hand()
    {
        LibraryItem[] items =
        [
            Episode(2426, "Angel", 1999, 1), Episode(2426, "Angel", 1999, 2), // Two files, one show.
            Episode(1396, "Breaking Bad", 2008, 1), // Scanned on the tracker: no note.
            Episode(95396, "Severance", 2022, 1), // Not on the tracker: no note.
            new("C:\\in\\Inception.mkv", [], LibraryKind.Movies, 27205, "Inception", 2010, "Inception (2010)"),
            new("C:\\in\\Dune.mkv", [], LibraryKind.Movies, 438631, "Dune", 2021, "Dune (2021)"),
        ];
        SeriesSummary[] series =
        [
            Show(2426, "Angel", addedByHand: true, watched: 5, aired: 22),
            Show(1396, "Breaking Bad", addedByHand: false, watched: 3, aired: 62),
        ];
        MovieItem[] movies =
        [
            new(1, "Inception", 2010, 27205, null, 0, null, Watched: true, AddedByHand: true),
            new(2, "Dune", 2021, 438631, null, 0, null, Watched: false, AddedByHand: true),
        ];

        Assert.Equal(
        [
            "Angel (1999) is already on your tracker (added by hand, 5 of 22 watched). These files will be joined to it, and your ticks will be sent to Jellyfin.",
            "Inception (2010) is already on your tracker (added by hand, watched). These files will be joined to it, and your tick will be sent to Jellyfin.",
            "Dune (2021) is already on your tracker (added by hand). These files will be joined to it.",
        ], HandAddedNotes.For(items, series, movies));
    }

    [Fact]
    public void A_show_with_nothing_watched_has_no_ticks_to_send()
    {
        var notes = HandAddedNotes.For([Episode(2426, "Angel", 1999, 1)], [Show(2426, "Angel", addedByHand: true, watched: 0, aired: 22)], []);

        Assert.Equal(["Angel (1999) is already on your tracker (added by hand, none watched yet). These files will be joined to it."], notes);
    }

    private static LibraryItem Episode(int tmdbId, string title, int year, int episode) =>
        new($"C:\\in\\{title} - S01E{episode:00}.mkv", [], LibraryKind.Tv, tmdbId, title, year, $"{title} ({year})", "Season 01", 1);

    private static SeriesSummary Show(int tmdbId, string title, bool addedByHand, int watched, int aired) =>
        new(tmdbId, title, null, tmdbId, "Tv", addedByHand ? null : title, "Ended", null, InLibrary: addedByHand ? 0 : aired, Missing: 0,
            Upcoming: 0, Problem: null, Watched: watched, Aired: addedByHand ? aired : 0, AddedByHand: addedByHand);
}
