using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Music;

namespace MediaRenamer.App.Features.Rename.FindAlbum;

/// <summary>
/// The Find the album dialog: search MusicBrainz by album and artist, or by a song's title (the albums it is on, with its
/// track number), and pick the album a group of music files is.
/// </summary>
public sealed partial class FindAlbumViewModel : ObservableObject
{
    private readonly IAlbumSource _source;
    private readonly int _fileCount;
    private int _searchVersion;

    public FindAlbumViewModel(IAlbumSource source, string? artist, string album, string? song, int fileCount, string example)
    {
        _source = source;
        _artist = artist ?? string.Empty;
        _album = album;
        _song = song ?? string.Empty;
        _fileCount = fileCount;
        Example = example;
        SourceName = source.Name;
    }

    /// <summary>One of the group's file names, so the user sees what is being matched.</summary>
    public string Example { get; }

    public string SourceName { get; }

    public ObservableCollection<AlbumResult> Results { get; } = [];

    [ObservableProperty]
    private string _artist;

    [ObservableProperty]
    private string _album;

    /// <summary>A song's title: when given, the search lists the albums it is on instead.</summary>
    [ObservableProperty]
    private string _song;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    private AlbumResult? _selected;

    [ObservableProperty]
    private string? _resultText;

    public bool HasSelection => Selected is not null;

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SearchAsync(CancellationToken cancellationToken)
    {
        var version = ++_searchVersion;
        Results.Clear();
        Selected = null;
        var (artist, album, song) = (Artist.Trim(), Album.Trim(), Song.Trim());
        if (album.Length == 0 && song.Length == 0)
        {
            ResultText = "Type the album's name, or a song's title.";
            return;
        }

        ResultText = $"Searching {SourceName}…";
        try
        {
            IReadOnlyList<AlbumListing> found;
            (AlbumListing Listing, bool IsSure)? best;
            if (song.Length > 0)
            {
                var albums = await _source.SearchTracksAsync(
                    artist.Length == 0 ? null : AlbumMatcher.MainArtist(artist), AlbumMatcher.WithoutFeaturing(song), cancellationToken);
                var ranked = AlbumMatcher.RankTracks(albums, artist.Length == 0 ? null : artist, song);
                found = ranked.Count > 0 ? ranked : albums; // Nothing of exactly that title: show what the search gave.
                best = AlbumMatcher.PickTrack(albums, artist.Length == 0 ? null : artist, song);
            }
            else
            {
                found = await _source.SearchAsync(artist, album, cancellationToken);
                best = AlbumMatcher.Pick(found, _fileCount, album);
            }

            if (version != _searchVersion)
            {
                return; // A newer search has started; its results win.
            }

            foreach (var listing in found)
            {
                Results.Add(new AlbumResult(listing, best?.IsSure == true && best.Value.Listing.Id == listing.Id));
            }

            Selected = Results.FirstOrDefault(r => r.Listing.Id == best?.Listing.Id) ?? Results.FirstOrDefault();
            ResultText = Results.Count switch
            {
                0 when song.Length > 0 => $"Nothing found on {SourceName}. Try the song's title alone, or add the artist.",
                0 => $"Nothing found on {SourceName}. Try the album's name alone, or its original title.",
                1 => $"1 result · {Files(_fileCount)} to match",
                var n => $"{n} results · {Files(_fileCount)} to match",
            };
        }
        catch (MetadataException ex)
        {
            ResultText = ex.Message;
        }
        catch (OperationCanceledException)
        {
            // Dialog closed.
        }
    }

    private static string Files(int count) => count == 1 ? "1 file" : $"{count} files";
}
