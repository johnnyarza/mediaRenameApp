namespace MediaRenamer.Core.Music;

/// <summary>What a music file's tags say. Text is trimmed; a missing value is null (a number of 0 counts as missing).</summary>
/// <param name="Artist">The track's artist ("Performer").</param>
/// <param name="AlbumArtist">The album's artist, the same on every track; "Various Artists" on most compilations.</param>
/// <param name="Disc">Disc number, for albums of more than one disc.</param>
/// <param name="DiscCount">How many discs the album has, when the tags say.</param>
/// <param name="IsCompilation">The compilation flag (iTunes "cpil", ID3 TCMP).</param>
/// <param name="MusicBrainzReleaseId">The MusicBrainz release the file was tagged from (Picard), or null.</param>
/// <param name="HasCover">The file holds a cover picture.</param>
/// <param name="Length">How long the song plays (from the audio, not a tag); null when unknown.</param>
public sealed record MusicTags(
    string? Artist,
    string? AlbumArtist,
    string? Album,
    string? Title,
    int? Track,
    int? Disc,
    int? DiscCount,
    int? Year,
    bool IsCompilation = false,
    string? MusicBrainzReleaseId = null,
    bool HasCover = false,
    TimeSpan? Length = null)
{
    /// <summary>A file whose tags couldn't be read, or that has none.</summary>
    public static MusicTags Empty { get; } = new(null, null, null, null, null, null, null, null);

    /// <summary>The album's artist: the album artist tag, else the track artist.</summary>
    public string? AlbumArtistOrArtist => AlbumArtist ?? Artist;
}
