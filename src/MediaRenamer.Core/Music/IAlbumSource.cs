namespace MediaRenamer.Core.Music;

/// <summary>A source of albums and their track lists (MusicBrainz). Every call can throw <see cref="Metadata.MetadataException"/>.</summary>
public interface IAlbumSource
{
    /// <summary>Name shown to the user: "MusicBrainz".</summary>
    string Name { get; }

    /// <summary>Albums (releases) called <paramref name="album"/>, by <paramref name="artist"/> when given; best match first.</summary>
    Task<IReadOnlyList<AlbumListing>> SearchAsync(string? artist, string album, CancellationToken cancellationToken = default);

    /// <summary>One album with its discs and tracks.</summary>
    /// <summary>
    /// The albums a song is on, each with the song's disc and track number there (<see cref="AlbumListing.Track"/>), for a
    /// file named "Artist - Title" without an album.
    /// </summary>
    Task<IReadOnlyList<AlbumListing>> SearchTracksAsync(string? artist, string title, CancellationToken cancellationToken = default);

    Task<AlbumRelease> GetAsync(string id, CancellationToken cancellationToken = default);
}
