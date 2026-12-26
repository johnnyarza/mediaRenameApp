namespace MediaRenamer.Core.Music;

/// <summary>One track of an <see cref="AlbumRelease"/>.</summary>
/// <param name="Artist">The track's artist, which differs from the album's on a compilation.</param>
/// <param name="Length">How long the track is on the release; null when the source doesn't say.</param>
public sealed record ReleaseTrack(int Disc, int Number, string Title, string Artist, TimeSpan? Length = null);
