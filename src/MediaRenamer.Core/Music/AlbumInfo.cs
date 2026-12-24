namespace MediaRenamer.Core.Music;

/// <summary>The album a group of music files was matched to: what its folders and file names are made from.</summary>
/// <param name="Artist">The album artist, "Various Artists" for a compilation.</param>
/// <param name="DiscCount">More than 1: track names get the disc number ("2-05").</param>
/// <param name="Source">Where the album came from: "tags" for the files' own tags.</param>
public sealed record AlbumInfo(string Artist, string Title, int? Year, int DiscCount, bool IsCompilation, string Source)
{
    public const string FromTags = "tags";

    public const string VariousArtists = "Various Artists";

    /// <summary>The cover shown in the side panel: a picture from the tags (saved to the cache) or the folder; or null.</summary>
    public Uri? CoverUrl { get; init; }
}
