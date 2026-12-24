using System.Globalization;
using MediaRenamer.Core.Music;

namespace MediaRenamer.App.Features.Rename.FindAlbum;

/// <summary>One album in the Find the album results.</summary>
public sealed record AlbumResult(AlbumListing Listing, bool IsBestMatch)
{
    public string TitleWithYear => Listing.Year is { } year ? $"{Listing.Title} ({year})" : Listing.Title;

    /// <summary>"Radiohead · 12 tracks · CD · GB", with "Compilation" or "Single" when it isn't an album.</summary>
    public string Details => string.Join(" · ", new[]
    {
        Listing.Artist,
        Listing.Kind switch
        {
            ReleaseKind.Album => null,
            ReleaseKind.Ep => "EP",
            var kind => kind.ToString(),
        },
        Listing.TrackCount == 1 ? "1 track" : $"{Listing.TrackCount.ToString(CultureInfo.InvariantCulture)} tracks",
        Listing.Format,
        Listing.Country,
    }.Where(p => !string.IsNullOrEmpty(p)));

    /// <summary>From a song search: "Track 13: Say Something · A Great Big World & Christina Aguilera"; null otherwise.</summary>
    public string? SongLine => Listing.Track is { } track
        ? $"{(track.Disc > 1 ? $"Disc {track.Disc}, track" : "Track")} {track.Number}: {track.Title} · {track.Artist}"
        : null;
}
