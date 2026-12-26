using System.Globalization;
using System.Net.Http.Headers;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Music;
using MediaRenamer.Providers.Caching;
using MediaRenamer.Providers.Sources;

namespace MediaRenamer.Providers.MusicBrainz;

/// <summary>
/// MusicBrainz (no key needed): albums and their track lists, for music files whose tags aren't enough. Covers come from
/// the Cover Art Archive.
/// </summary>
/// <remarks>MusicBrainz allows one request a second, from a client that names itself in its User-Agent.</remarks>
public sealed class MusicBrainzClient : IAlbumSource
{
    /// <summary>Base address to give the <see cref="HttpClient"/>.</summary>
    public static readonly Uri DefaultBaseAddress = new("https://musicbrainz.org/ws/2/");

    /// <summary>A plain name for the User-Agent, as MusicBrainz asks; nothing about the user.</summary>
    public static readonly ProductInfoHeaderValue UserAgent = new("MediaRenamer", "1.0");

    private readonly SourceHttp _http;

    /// <param name="http">An HttpClient whose BaseAddress is <see cref="DefaultBaseAddress"/>.</param>
    public MusicBrainzClient(HttpClient http, IResponseCache cache, TimeProvider timeProvider, TimeSpan? retryDelay = null) =>
        _http = new SourceHttp(Name, http, cache, new RequestPacer(1, TimeSpan.FromSeconds(1.1), timeProvider), retryDelay ?? TimeSpan.FromSeconds(2));

    public string Name => "MusicBrainz";

    public async Task<IReadOnlyList<AlbumListing>> SearchAsync(string? artist, string album, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(album))
        {
            return [];
        }

        var query = $"release:{Phrase(album)}" + (string.IsNullOrWhiteSpace(artist) ? string.Empty : $" AND artist:{Phrase(artist)}");
        var found = await GetAsync<MbReleaseSearch>($"release/?query={Uri.EscapeDataString(query)}&limit=15&fmt=json", cancellationToken);
        return [.. (found.Releases ?? [])
            .Where(r => !string.IsNullOrEmpty(r.Id) && !string.IsNullOrWhiteSpace(r.Title))
            .Select(r => new AlbumListing(
                r.Id!,
                r.Title!.Trim(),
                Credit(r.ArtistCredit) ?? "Unknown artist",
                YearOf(r.Date),
                r.TrackCount ?? (r.Media ?? []).Sum(m => m.TrackCount ?? 0),
                Math.Max((r.Media ?? []).Count, 1),
                Formats(r.Media),
                r.Country,
                r.Score ?? 0)
            {
                CoverUrl = CoverOf(r.Id!),
            })];
    }

    public async Task<IReadOnlyList<AlbumListing>> SearchTracksAsync(string? artist, string title, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return [];
        }

        // A well-known song has dozens of recordings (radio edit, live, remixes) and the search ranks them all alike, so
        // the one on its artist's album can be missing from the first page: ask for official studio albums first, then
        // for everything, and keep both.
        var query = $"recording:{Phrase(title)}" + (string.IsNullOrWhiteSpace(artist) ? string.Empty : $" AND artist:{Phrase(artist)}");
        IReadOnlyList<AlbumListing> onAlbums;
        try
        {
            onAlbums = await SearchRecordingsAsync(
                $"{query} AND status:official AND primarytype:album AND -secondarytype:compilation AND -secondarytype:live", 50, cancellationToken);
        }
        catch (MetadataException)
        {
            onAlbums = []; // MusicBrainz turns big searches away when busy; the plain one may still get through.
        }

        var all = await SearchRecordingsAsync(query, 25, cancellationToken);
        var seen = new HashSet<(string, int, int)>();
        return [.. onAlbums.Concat(all).Where(l => seen.Add((l.Id, l.Track!.Disc, l.Track.Number)))];
    }

    private async Task<IReadOnlyList<AlbumListing>> SearchRecordingsAsync(string query, int limit, CancellationToken cancellationToken)
    {
        var found = await GetAsync<MbRecordingSearch>(
            $"recording/?query={Uri.EscapeDataString(query)}&limit={limit.ToString(CultureInfo.InvariantCulture)}&fmt=json", cancellationToken);
        var listings = new List<AlbumListing>();
        foreach (var recording in found.Recordings ?? [])
        {
            var songArtist = Credit(recording.ArtistCredit) ?? "Unknown artist";
            foreach (var release in (recording.Releases ?? []).Where(r => !string.IsNullOrEmpty(r.Id) && !string.IsNullOrWhiteSpace(r.Title)))
            {
                // The release lists the song once, on its medium, after "track-offset" other tracks.
                if ((release.Media ?? []).FirstOrDefault(m => m.Track is { Count: > 0 }) is not { } medium)
                {
                    continue;
                }

                var track = new ReleaseTrack(
                    medium.Position ?? 1, (medium.TrackOffset ?? 0) + 1, medium.Track![0].Title?.Trim() ?? recording.Title?.Trim() ?? string.Empty, songArtist);
                var releaseArtist = Credit(release.ArtistCredit) ?? songArtist; // Left out when it is the song's artist.
                listings.Add(new AlbumListing(
                    release.Id!,
                    release.Title!.Trim(),
                    releaseArtist,
                    YearOf(release.Date),
                    release.TrackCount ?? medium.TrackCount ?? 0,
                    Math.Max(release.Media?.Count ?? 1, medium.Position ?? 1),
                    Formats(release.Media),
                    release.Country,
                    recording.Score ?? 0)
                {
                    CoverUrl = CoverOf(release.Id!),
                    Track = track,
                    // Not every collection is marked as one; "Various Artists" always is.
                    Kind = string.Equals(releaseArtist, AlbumInfo.VariousArtists, StringComparison.OrdinalIgnoreCase)
                        ? ReleaseKind.Compilation
                        : KindOf(release.ReleaseGroup),
                    IsOfficial = string.Equals(release.Status, "Official", StringComparison.OrdinalIgnoreCase),
                });
            }
        }

        return listings;
    }

    public async Task<AlbumRelease> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        var release = await GetAsync<MbRelease>($"release/{Uri.EscapeDataString(id)}?inc=recordings+artist-credits&fmt=json", cancellationToken);
        var artist = Credit(release.ArtistCredit) ?? "Unknown artist";
        var media = (release.Media ?? []).OrderBy(m => m.Position ?? 0).ToList();
        var tracks = media
            .SelectMany((m, index) => (m.Tracks ?? [])
                .Where(t => t.Position is not null && !string.IsNullOrWhiteSpace(t.Title))
                .Select(t => new ReleaseTrack(index + 1, t.Position!.Value, t.Title!.Trim(), Credit(t.ArtistCredit) ?? artist,
                    t.Length is > 0 and var ms ? TimeSpan.FromMilliseconds(ms) : null)))
            .ToList();
        if (tracks.Count == 0)
        {
            throw new MetadataException(MetadataErrorKind.NotFound, "MusicBrainz lists no tracks for this album.");
        }

        return new AlbumRelease(release.Id ?? id, release.Title?.Trim() ?? "Unknown album", artist, YearOf(release.Date), tracks)
        {
            CoverUrl = CoverOf(release.Id ?? id),
        };
    }

    /// <summary>The front cover in the Cover Art Archive, 250 px; the address answers 404 when the album has none.</summary>
    private static Uri CoverOf(string id) => new($"https://coverartarchive.org/release/{Uri.EscapeDataString(id)}/front-250");

    /// <summary>A quoted Lucene phrase: only " and \ need escaping inside quotes.</summary>
    private static string Phrase(string text) => "\"" + text.Trim().Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static string? Credit(IReadOnlyList<MbArtistCredit>? credits)
    {
        var text = string.Concat((credits ?? []).Select(c => (c.Name ?? string.Empty) + (c.Joinphrase ?? string.Empty))).Trim();
        return text.Length == 0 ? null : text;
    }

    private static ReleaseKind KindOf(MbReleaseGroup? group)
    {
        var secondary = group?.SecondaryTypes ?? [];
        if (secondary.Contains("Compilation", StringComparer.OrdinalIgnoreCase))
        {
            return ReleaseKind.Compilation;
        }

        if (secondary.Contains("Soundtrack", StringComparer.OrdinalIgnoreCase))
        {
            return ReleaseKind.Soundtrack;
        }

        if (secondary.Count > 0)
        {
            return ReleaseKind.Other; // Live, remix, DJ-mix…
        }

        return group?.PrimaryType switch
        {
            "Album" => ReleaseKind.Album,
            "EP" => ReleaseKind.Ep,
            "Single" => ReleaseKind.Single,
            _ => ReleaseKind.Other,
        };
    }

    /// <summary>"CD", "2×CD", "CD + DVD".</summary>
    private static string? Formats(IReadOnlyList<MbMedium>? media)
    {
        var groups = (media ?? []).Select(m => m.Format).OfType<string>().GroupBy(f => f).ToList();
        return groups.Count == 0 ? null : string.Join(" + ", groups.Select(g => g.Count() > 1 ? $"{g.Count()}×{g.Key}" : g.Key));
    }

    private static int? YearOf(string? date) =>
        date is { Length: >= 4 } && int.TryParse(date.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var year) ? year : null;

    private Task<T> GetAsync<T>(string url, CancellationToken cancellationToken)
        where T : class =>
        _http.SendAsync<T>($"musicbrainz/{url}", () =>
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.UserAgent.Add(UserAgent);
            return request;
        }, cancellationToken);
}
