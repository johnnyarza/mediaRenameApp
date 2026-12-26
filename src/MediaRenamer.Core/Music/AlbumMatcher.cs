using System.Globalization;
using System.Text.RegularExpressions;
using MediaRenamer.Core.Matching;

namespace MediaRenamer.Core.Music;

/// <summary>Finds an album for music files whose tags aren't enough, and lines the files up with its tracks.</summary>
public static partial class AlbumMatcher
{
    /// <summary>
    /// What to search for: the album and artist the tags give, else what the album folder's name says
    /// ("Radiohead - OK Computer (1997) [FLAC]"); null when there is no album name at all.
    /// </summary>
    public static (string? Artist, string Album)? QueryFor(IReadOnlyList<(string Path, MusicTags Tags)> files)
    {
        var album = MostCommon(files.Select(f => f.Tags.Album));
        var artist = MostCommon(files.Select(f => f.Tags.AlbumArtistOrArtist));
        if (album is not null)
        {
            return (artist, album);
        }

        var folder = Path.GetFileName(AlbumGrouping.AlbumFolder(files[0].Path));
        var (folderArtist, folderAlbum) = FromFolderName(folder);
        return folderAlbum.Length == 0 ? null : (artist ?? folderArtist, folderAlbum);
    }

    /// <summary>"Radiohead - OK Computer (1997) [FLAC]" gives ("Radiohead", "OK Computer"); without " - " the whole name is the album.</summary>
    public static (string? Artist, string Album) FromFolderName(string name)
    {
        var clean = Spaces().Replace(Noise().Replace(name.Replace('_', ' '), " "), " ").Trim(' ', '-', '.');
        var dash = clean.IndexOf(" - ", StringComparison.Ordinal);
        return dash > 0 ? (clean[..dash].Trim(), clean[(dash + 3)..].Trim(' ', '-')) : (null, clean);
    }

    /// <summary>
    /// The listing to use: the best score among those with as many tracks as there are files (else the best score),
    /// and whether that is sure (a high score and the same number of tracks). With <paramref name="album"/>, only listings
    /// of that name count (an edition in brackets aside): MusicBrainz also scores "Music! Music! Music!" high for "Music".
    /// </summary>
    public static (AlbumListing Listing, bool IsSure)? Pick(IReadOnlyList<AlbumListing> listings, int fileCount, string? album = null)
    {
        var good = listings.Where(l => l.Score >= 80 && (album is null || SameAlbumTitle(l.Title, album))).ToList();
        var pick = good.Where(l => l.TrackCount == fileCount).OrderByDescending(l => l.Score).FirstOrDefault()
            ?? good.OrderByDescending(l => l.Score).FirstOrDefault();
        return pick is null ? null : (pick, pick.Score >= 95 && pick.TrackCount == fileCount);
    }

    /// <summary>
    /// A song to look for, for a group of one file without an album tag: the title and artist from its tags, else from its
    /// name ("A Great Big World, Christina Aguilera - Say Something.mp3"). Null for a file whose name starts with a track
    /// number (a track of an album) or doesn't say the artist.
    /// </summary>
    public static (string Artist, string Title)? SongQueryFor((string Path, MusicTags Tags) file)
    {
        var (path, tags) = file;
        if (tags.Album is not null || tags.Track is not null || TrackNumberFirst().IsMatch(Path.GetFileNameWithoutExtension(path)))
        {
            return null;
        }

        return tags is { Title: { } title, AlbumArtistOrArtist: { } artist } ? (artist, title) : SongOfFileName(path);
    }

    /// <summary>
    /// "Artist - Title" from a file name, without what Windows and video sites add (" - Copy", "(Official Video)",
    /// "[320kbps]"); null without " - ".
    /// </summary>
    public static (string Artist, string Title)? SongOfFileName(string path)
    {
        var stem = Path.GetFileNameWithoutExtension(path).Replace('_', ' ');
        stem = CopySuffix().Replace(stem, string.Empty);
        stem = Spaces().Replace(SongNoise().Replace(stem, " "), " ").Trim(' ', '-', '.');
        var dash = stem.IndexOf(" - ", StringComparison.Ordinal);
        if (dash <= 0)
        {
            return null;
        }

        var (artist, title) = (stem[..dash].Trim(), stem[(dash + 3)..].Trim(' ', '-'));
        return artist.Length == 0 || title.Length == 0 ? null : (artist, title);
    }

    /// <summary>
    /// The album for a song: among the listings of that title, the one crediting most of the file's artists, then an
    /// official release, then one of the artist's own, then an album over an EP, a single, a soundtrack and last a
    /// compilation, then the earliest. Sure when the title and an artist agree on an official release.
    /// </summary>
    public static (AlbumListing Listing, bool IsSure)? PickTrack(IReadOnlyList<AlbumListing> listings, string? artist, string title)
    {
        var pick = RankTracks(listings, artist, title).FirstOrDefault();
        return pick is null ? null : (pick, ArtistNames(artist).Count > 0 && pick.IsOfficial);
    }

    /// <summary>The listings of the song, best first, as <see cref="PickTrack"/> orders them; others are left out.</summary>
    public static IReadOnlyList<AlbumListing> RankTracks(IReadOnlyList<AlbumListing> listings, string? artist, string title)
    {
        var names = ArtistNames(artist);
        return [.. listings
            .Where(l => l.Track is { } track && SameTitle(WithoutFeaturing(track.Title), WithoutFeaturing(title)))
            .Select(l => (Listing: l, Artists: names.Count(n => TitleKey.Of(l.Track!.Artist).Contains(n, StringComparison.Ordinal))))
            .Where(c => names.Count == 0 || c.Artists > 0)
            .OrderByDescending(c => c.Artists)
            .ThenByDescending(c => c.Listing.IsOfficial)
            .ThenByDescending(c => names.Any(n => TitleKey.Of(c.Listing.Artist).Contains(n, StringComparison.Ordinal))) // The artist's own release.
            .ThenBy(c => c.Listing.Kind)
            .ThenBy(c => c.Listing.Year ?? int.MaxValue)
            .ThenByDescending(c => c.Listing.Score)
            .Select(c => c.Listing)];
    }

    /// <summary>
    /// The first of several artists, for the search: MusicBrainz finds nothing for "A Great Big World, Christina Aguilera",
    /// while its credit reads "A Great Big World &amp; Christina Aguilera".
    /// </summary>
    public static string MainArtist(string artist) =>
        ArtistSeparators().Split(artist).Select(a => a.Trim()).FirstOrDefault(a => a.Length > 0) ?? artist.Trim();

    /// <summary>A song's title for the search: "Say Something (feat. Christina Aguilera)" is "Say Something" on MusicBrainz.</summary>
    public static string WithoutFeaturing(string title) => Featuring().Replace(title, string.Empty).Trim();

    /// <summary>
    /// The track of each file, in order of <paramref name="files"/>: by the disc and track number in its tags; by its title
    /// (tag, else file name); by the number its file name starts with; and, when there are as many files left as tracks
    /// left, by their place. A track goes to one file only: when the tags of several files claim the same track (a file
    /// tagged wrongly elsewhere), it goes to the one whose file name says that title or, failing that, whose length is
    /// closest, and the others are placed by the rest.
    /// </summary>
    public static IReadOnlyList<TrackMatch> AssignTracks(AlbumRelease release, IReadOnlyList<(string Path, MusicTags Tags)> files)
    {
        var result = new TrackMatch?[files.Count];
        var free = release.Tracks.ToList();
        var multiDisc = release.DiscCount > 1;

        void Take(int index, ReleaseTrack? track, bool sure)
        {
            if (track is not null && result[index] is null && free.Remove(track))
            {
                result[index] = new TrackMatch(track, sure);
            }
        }

        // 1. Track numbers in the tags (sure when the title agrees, or there is none to compare).
        var claims = new List<(int Index, ReleaseTrack Track)>();
        for (var i = 0; i < files.Count; i++)
        {
            var (path, tags) = files[i];
            if (tags.Track is not { } number)
            {
                continue;
            }

            var disc = tags.Disc ?? DiscOfFolder(path) ?? 1;
            var track = free.FirstOrDefault(t => t.Number == number && (!multiDisc || t.Disc == disc));
            if (track is not null && (tags.Title is null || SameTitle(tags.Title, track.Title)))
            {
                claims.Add((i, track));
            }
        }

        var contested = new HashSet<int>(); // Claimed a track along with another file: their tags can't be trusted.
        foreach (var claimed in claims.GroupBy(c => c.Track))
        {
            if (claimed.Count() == 1)
            {
                Take(claimed.First().Index, claimed.Key, sure: true);
            }
            else
            {
                contested.UnionWith(claimed.Select(c => c.Index));
                if (Likeliest(claimed.Key, [.. claimed.Select(c => c.Index)], files) is { } winner)
                {
                    Take(winner, claimed.Key, sure: true);
                }
            }
        }

        // 2. Titles: the tag's, else (or when no free track has it) the file name's. A file whose tags named another track
        //    of the album is placed by its file name only as a guess.
        for (var i = 0; i < files.Count; i++)
        {
            if (result[i] is not null)
            {
                continue;
            }

            var (path, tags) = files[i];
            var byTag = tags.Title is { } tagTitle && !contested.Contains(i) ? free.Where(t => SameTitle(tagTitle, t.Title)).ToList() : [];
            if (byTag.Count == 1)
            {
                Take(i, byTag[0], sure: true);
                continue;
            }

            var byName = free.Where(t => SameTitle(TitleOfFileName(path), t.Title)).ToList();
            if (byName.Count == 1)
            {
                var tagsSaidOther = contested.Contains(i) || tags.Title is { } said && !SameTitle(said, byName[0].Title);
                Take(i, byName[0], sure: !tagsSaidOther);
            }
        }

        // 3. The number the file name starts with: "05 - x", "1-05 x", "105 x" on a disc album.
        for (var i = 0; i < files.Count; i++)
        {
            if (result[i] is null && NumberOfFileName(files[i].Path, multiDisc, DiscOfFolder(files[i].Path)) is var (disc, number))
            {
                Take(i, free.FirstOrDefault(t => t.Number == number && t.Disc == disc), sure: false);
            }
        }

        // 4. As many files left as tracks left: by their place.
        var left = Enumerable.Range(0, files.Count).Where(i => result[i] is null).OrderBy(i => files[i].Path, Files.NaturalComparer.Instance).ToList();
        if (left.Count > 0 && left.Count == free.Count)
        {
            var tracks = free.OrderBy(t => t.Disc).ThenBy(t => t.Number).ToList();
            for (var k = 0; k < left.Count; k++)
            {
                Take(left[k], tracks[k], sure: false);
            }
        }

        return [.. result.Select(r => r ?? new TrackMatch(null, false))];
    }

    /// <summary>
    /// Of several files whose tags claim <paramref name="track"/>: the one whose file name says its title, else the one
    /// whose length is closest to the track's (by more than a second); null when nothing tells them apart.
    /// </summary>
    private static int? Likeliest(ReleaseTrack track, IReadOnlyList<int> claimants, IReadOnlyList<(string Path, MusicTags Tags)> files)
    {
        var named = claimants.Where(i => SameTitle(TitleOfFileName(files[i].Path), track.Title)).ToList();
        if (named.Count == 1)
        {
            return named[0];
        }

        if (track.Length is not { } length || claimants.Any(i => files[i].Tags.Length is null))
        {
            return null;
        }

        var byLength = claimants.OrderBy(i => (files[i].Tags.Length!.Value - length).Duration()).ToList();
        var (best, next) = ((files[byLength[0]].Tags.Length!.Value - length).Duration(), (files[byLength[1]].Tags.Length!.Value - length).Duration());
        return next - best > TimeSpan.FromSeconds(1) ? byLength[0] : null;
    }

    /// <summary>Whether the tags of two files give the same disc and track number.</summary>
    public static bool TracksClaimedTwice(IReadOnlyList<MusicTags> tags) =>
        tags.Where(t => t.Track is not null).GroupBy(t => (t.Disc ?? 1, t.Track)).Any(g => g.Count() > 1);

    /// <summary>The album from the source, as the names are made from.</summary>
    public static AlbumInfo AlbumOf(AlbumRelease release, string source) =>
        new(release.Artist, release.Title, release.Year, release.DiscCount,
            string.Equals(release.Artist, AlbumInfo.VariousArtists, StringComparison.OrdinalIgnoreCase), source)
        {
            CoverUrl = release.CoverUrl,
        };

    /// <summary>The file's tags with what the album's track says: title, numbers, artists, album and year.</summary>
    public static MusicTags TagsFor(MusicTags tags, ReleaseTrack track, AlbumRelease release) => tags with
    {
        Title = track.Title,
        Artist = track.Artist,
        AlbumArtist = release.Artist,
        Album = release.Title,
        Track = track.Number,
        Disc = track.Disc,
        DiscCount = release.DiscCount,
        Year = release.Year ?? tags.Year,
    };

    private static bool SameAlbumTitle(string listing, string album)
    {
        var (x, y) = (TitleKey.Of(Brackets().Replace(listing, " ")), TitleKey.Of(Brackets().Replace(album, " ")));
        return x.Length > 0 && x == y;
    }

    /// <summary>"A Great Big World, Christina Aguilera" and "X feat. Y" give each name, as title keys.</summary>
    private static List<string> ArtistNames(string? artist) =>
        artist is null
            ? []
            : [.. ArtistSeparators().Split(artist).Select(TitleKey.Of).Where(k => k.Length > 0).Distinct()];

    private static bool SameTitle(string a, string b)
    {
        var (x, y) = (TitleKey.Of(a), TitleKey.Of(b));
        return x.Length > 0 && x == y;
    }

    /// <summary>"05 - Paranoid Android.mp3" gives "Paranoid Android"; "Radiohead - 05 - Airbag" gives "Airbag".</summary>
    private static string TitleOfFileName(string path)
    {
        var stem = Path.GetFileNameWithoutExtension(path);
        var parts = stem.Split(" - ", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return LeadingNumber().Replace(parts.Length > 0 ? parts[^1] : stem, string.Empty).Trim();
    }

    private static (int Disc, int Number)? NumberOfFileName(string path, bool multiDisc, int? folderDisc)
    {
        var stem = Path.GetFileNameWithoutExtension(path);
        if (DiscAndTrack().Match(stem) is { Success: true } both)
        {
            return (Int(both.Groups[1].Value), Int(both.Groups[2].Value));
        }

        if (StartNumber().Match(stem) is not { Success: true } m)
        {
            return null;
        }

        var number = Int(m.Groups[1].Value);
        return multiDisc && folderDisc is null && m.Groups[1].Value.Length == 3 ? (number / 100, number % 100) : (folderDisc ?? 1, number);
    }

    /// <summary>The disc number of a "CD2" / "Disc 2" folder, or null.</summary>
    private static int? DiscOfFolder(string path)
    {
        var folder = Path.GetFileName(Path.GetDirectoryName(path) ?? string.Empty);
        return AlbumGrouping.IsDiscFolder(folder) && DigitsAtEnd().Match(folder) is { Success: true } m ? Int(m.Value) : null;
    }

    private static int Int(string digits) => int.Parse(digits, CultureInfo.InvariantCulture);

    private static string? MostCommon(IEnumerable<string?> values) =>
        values.OfType<string>().GroupBy(v => v, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();

    [GeneratedRegex(@"\[[^\]]*\]|\{[^}]*\}|\((?:19|20)\d{2}\)|\((?:[^)]*(?:flac|mp3|kbps|web|cd|vinyl|deluxe|remaster)[^)]*)\)", RegexOptions.IgnoreCase)]
    private static partial Regex Noise();

    [GeneratedRegex(@"\s*-\s*Copy(?:\s*\(\d+\))?\s*$|\s*\(\d+\)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex CopySuffix();

    [GeneratedRegex(@"\[[^\]]*\]|\((?:official|lyrics?|audio|video|hd|hq|visualizer|explicit|clean)[^)]*\)", RegexOptions.IgnoreCase)]
    private static partial Regex SongNoise();

    [GeneratedRegex(@"\s*[\(\[]?\s*\b(?:feat\.?|ft\.?|featuring)\s[^\)\]]*[\)\]]?", RegexOptions.IgnoreCase)]
    private static partial Regex Featuring();

    [GeneratedRegex(@"\s*(?:,|&|\+|/|\bx\b|\band\b|\bvs\.?|\bfeat\.?|\bft\.?|\bfeaturing\b)\s*", RegexOptions.IgnoreCase)]
    private static partial Regex ArtistSeparators();

    [GeneratedRegex(@"\([^)]*\)|\[[^\]]*\]")]
    private static partial Regex Brackets();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^\s*\d{1,3}\s*[-._)]?\s*")]
    private static partial Regex LeadingNumber();

    [GeneratedRegex(@"^\s*(\d)\s*[-.]\s*(\d{1,2})\b")]
    private static partial Regex DiscAndTrack();

    [GeneratedRegex(@"^\s*(\d{1,3})(?!\d)")]
    private static partial Regex StartNumber();

    /// <summary>"05 - Title", "05. Title", "1-05 Title"; not "2Pac - Changes".</summary>
    [GeneratedRegex(@"^\s*\d{1,3}(?:\s*[-._)]|\s)")]
    private static partial Regex TrackNumberFirst();

    [GeneratedRegex(@"\d{1,2}$")]
    private static partial Regex DigitsAtEnd();
}
