namespace MediaRenamer.Core.Music;

/// <summary>An album in search results, before its tracks are loaded.</summary>
/// <param name="Format">"CD", "2×CD", "Digital Media", when known.</param>
/// <param name="Score">How well it matches the search, 0–100 (MusicBrainz's score).</param>
public sealed record AlbumListing(
    string Id, string Title, string Artist, int? Year, int TrackCount, int DiscCount, string? Format, string? Country, int Score)
{
    /// <summary>The front cover (Cover Art Archive); the picture may not exist.</summary>
    public Uri? CoverUrl { get; init; }

    /// <summary>From a song search: the song on this album, with its disc and track number; null from an album search.</summary>
    public ReleaseTrack? Track { get; init; }

    public ReleaseKind Kind { get; init; } = ReleaseKind.Album;

    /// <summary>An official release, not a promotion, bootleg or pseudo-release.</summary>
    public bool IsOfficial { get; init; } = true;
}
