namespace MediaRenamer.Core.Music;

/// <summary>An album with its tracks, as the source lists it.</summary>
public sealed record AlbumRelease(string Id, string Title, string Artist, int? Year, IReadOnlyList<ReleaseTrack> Tracks)
{
    /// <summary>The front cover (Cover Art Archive); the picture may not exist.</summary>
    public Uri? CoverUrl { get; init; }

    public int DiscCount => Tracks.Count == 0 ? 1 : Tracks.Max(t => t.Disc);
}
