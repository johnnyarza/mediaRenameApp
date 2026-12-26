using System.Text.Json.Serialization;

namespace MediaRenamer.Providers.MusicBrainz;

/// <summary>/release?query=…: matching releases.</summary>
internal sealed record MbReleaseSearch(IReadOnlyList<MbRelease>? Releases);

/// <summary>/recording?query=…: matching songs, each with the releases it is on.</summary>
internal sealed record MbRecordingSearch(IReadOnlyList<MbRecording>? Recordings);

/// <summary>A song (a recording), in search results.</summary>
internal sealed record MbRecording(
    string? Id,
    string? Title,
    int? Score,
    [property: JsonPropertyName("artist-credit")] IReadOnlyList<MbArtistCredit>? ArtistCredit,
    IReadOnlyList<MbRelease>? Releases);

/// <summary>A release, in search results or with its tracks (inc=recordings+artist-credits).</summary>
internal sealed record MbRelease(
    string? Id,
    string? Title,
    string? Date,
    string? Country,
    int? Score,
    [property: JsonPropertyName("track-count")] int? TrackCount,
    [property: JsonPropertyName("artist-credit")] IReadOnlyList<MbArtistCredit>? ArtistCredit,
    IReadOnlyList<MbMedium>? Media,
    string? Status = null,
    [property: JsonPropertyName("release-group")] MbReleaseGroup? ReleaseGroup = null);

/// <summary>What a release is: an album, single or EP, and maybe a compilation or soundtrack.</summary>
internal sealed record MbReleaseGroup(
    [property: JsonPropertyName("primary-type")] string? PrimaryType,
    [property: JsonPropertyName("secondary-types")] IReadOnlyList<string>? SecondaryTypes);

/// <summary>One name in an artist credit; the credit is the names joined by their join phrases ("A feat. B").</summary>
internal sealed record MbArtistCredit(string? Name, string? Joinphrase);

/// <summary>
/// A disc (CD, vinyl side, digital medium). With a release's tracks it has <see cref="Tracks"/>; in a song search, the one
/// track that is the song (<see cref="Track"/>), after <see cref="TrackOffset"/> others.
/// </summary>
internal sealed record MbMedium(
    int? Position,
    string? Format,
    [property: JsonPropertyName("track-count")] int? TrackCount,
    IReadOnlyList<MbTrack>? Tracks,
    IReadOnlyList<MbTrack>? Track = null,
    [property: JsonPropertyName("track-offset")] int? TrackOffset = null);

internal sealed record MbTrack(
    int? Position,
    string? Title,
    int? Length,
    [property: JsonPropertyName("artist-credit")] IReadOnlyList<MbArtistCredit>? ArtistCredit);
