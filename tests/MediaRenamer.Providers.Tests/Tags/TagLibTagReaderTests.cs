using MediaRenamer.Core.Music;
using MediaRenamer.Providers.Tags;
using MediaRenamer.Providers.Tests.TestHelpers;

namespace MediaRenamer.Providers.Tests.Tags;

public sealed class TagLibTagReaderTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "MediaRenamerTags-" + Guid.NewGuid().ToString("N"));

    public TagLibTagReaderTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Reads_the_tags_and_cover_of_an_mp3()
    {
        var path = SilentMp3("track.mp3");
        using (var file = TagLib.File.Create(path))
        {
            file.Tag.Performers = ["Radiohead"];
            file.Tag.AlbumArtists = ["Radiohead"];
            file.Tag.Album = " OK Computer ";
            file.Tag.Title = "Paranoid Android";
            file.Tag.Track = 2;
            file.Tag.Disc = 1;
            file.Tag.DiscCount = 1;
            file.Tag.Year = 1997;
            file.Tag.Pictures = [new TagLib.Picture(new TagLib.ByteVector([0xFF, 0xD8, 0xFF, 0xE0])) { Type = TagLib.PictureType.FrontCover, MimeType = "image/jpeg" }];
            ((TagLib.Id3v2.Tag)file.GetTag(TagLib.TagTypes.Id3v2, create: true)).IsCompilation = true;
            file.Save();
        }

        var reader = new TagLibTagReader();
        var tags = reader.Read(path);
        var cover = reader.ReadCover(path);

        Assert.Equal(new MusicTags("Radiohead", "Radiohead", "OK Computer", "Paranoid Android", 2, 1, 1, 1997, IsCompilation: true, HasCover: true), tags with { Length = null });
        Assert.True(tags.Length > TimeSpan.Zero); // From the audio: lets two files tagged as the same track be told apart.
        Assert.NotNull(cover);
        Assert.Equal(".jpg", cover.Extension);
        Assert.Equal(4, cover.Data.Length);
    }

    [Fact]
    public void A_file_without_tags_has_empty_tags()
    {
        var tags = new TagLibTagReader().Read(SilentMp3("bare.mp3"));

        Assert.Equal(MusicTags.Empty, tags with { Length = null });
    }

    [Fact]
    public void A_file_that_is_not_music_has_empty_tags()
    {
        var path = Path.Combine(_folder, "broken.flac");
        File.WriteAllText(path, "not a flac file");

        var reader = new TagLibTagReader();

        Assert.Equal(MusicTags.Empty, reader.Read(path));
        Assert.Null(reader.ReadCover(path));
    }

    private string SilentMp3(string name) => SilentAudio.Mp3(Path.Combine(_folder, name));
}
