namespace MediaRenamer.Core.Music;

/// <summary>One track of an <see cref="AlbumRelease"/>.</summary>
/// <param name="Artist">The track's artist, which differs from the album's on a compilation.</param>
public sealed record ReleaseTrack(int Disc, int Number, string Title, string Artist);
