using MediaRenamer.Core.Naming;
using MediaRenamer.Core.Planning;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Music;

/// <summary>Works out an album from its files' tags, and the new name of each file.</summary>
public static class MusicPlanner
{
    /// <summary>
    /// The album the tracks' tags describe: the album name, the album artist (the most common track artist when no track
    /// has one; "Various Artists" for a compilation or when no artist has most of the tracks), the year most tracks give,
    /// and the number of discs.
    /// </summary>
    /// <returns>The album, or why the tags aren't enough.</returns>
    public static (AlbumInfo? Album, string? Problem) AlbumFromTags(IReadOnlyCollection<MusicTags> tracks)
    {
        if (MostCommon(tracks.Select(t => t.Album)) is not { } title)
        {
            return (null, "The tags have no album name.");
        }

        var compilation = tracks.Count(t => t.IsCompilation) * 2 > tracks.Count;
        var artist = MostCommon(tracks.Select(t => t.AlbumArtist));
        if (artist is null)
        {
            var artists = tracks.Select(t => t.Artist).OfType<string>().ToList();
            if (artists.Count == 0 && !compilation)
            {
                return (null, "The tags have no artist.");
            }

            var top = MostCommon(artists);
            artist = !compilation && top is not null && artists.Count(a => a == top) * 2 >= tracks.Count ? top : AlbumInfo.VariousArtists;
        }

        var discs = Math.Max(
            tracks.Select(t => t.DiscCount ?? 0).DefaultIfEmpty().Max(),
            tracks.Select(t => t.Disc ?? 0).DefaultIfEmpty().Max());
        var year = MostCommon(tracks.Select(t => t.Year));
        return (new AlbumInfo(artist, title, year, Math.Max(discs, 1), compilation || artist == AlbumInfo.VariousArtists, AlbumInfo.FromTags), null);
    }

    /// <summary>The new name of one track of <paramref name="album"/>.</summary>
    /// <param name="matchIsSure">False when the album was a guess: the track is to check.</param>
    /// <param name="checkNote">Why this track is to check (it was matched to the album's track by its place); null when it isn't.</param>
    public static PlannedName PlanTrack(
        string currentName, MusicTags tags, AlbumInfo album, NamingSettings naming, bool matchIsSure = true, string? checkNote = null)
    {
        var disc = album.DiscCount > 1 ? tags.Disc ?? 1 : (int?)null;
        var number = new TrackNumber(disc, tags.Track);
        if (tags.Title is not { } title)
        {
            return PlannedName.NoMatch("The tags have no title for this track.") with { Track = number };
        }

        var values = Values(album, tags) with { Title = title, Disc = disc, Track = tags.Track };
        var newName = MediaNamer.TrackFile(naming, values, Path.GetExtension(currentName).ToLowerInvariant());
        var (status, message) = (tags.Track, matchIsSure) switch
        {
            (null, _) => (RenameStatus.Check, "The tags have no track number."),
            (_, false) => (RenameStatus.Check, "The album was a guess. Check it."),
            _ when checkNote is not null => (RenameStatus.Check, checkNote),
            _ => (RenameStatus.Ready, (string?)null),
        };
        return new PlannedName(status, newName, message) { Track = number };
    }

    /// <summary>The artist and album folders of <paramref name="album"/>: "Radiohead", "OK Computer (1997)".</summary>
    public static (string ArtistFolder, string AlbumFolder) Folders(AlbumInfo album, NamingSettings naming) =>
        MediaNamer.MusicFolders(naming, Values(album, null));

    private static TemplateValues Values(AlbumInfo album, MusicTags? tags) => new()
    {
        Artist = tags?.Artist ?? album.Artist,
        AlbumArtist = album.Artist,
        Album = album.Title,
        Year = album.Year,
    };

    private static T? MostCommon<T>(IEnumerable<T?> values) =>
        values.Where(v => v is not null).GroupBy(v => v).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
}
