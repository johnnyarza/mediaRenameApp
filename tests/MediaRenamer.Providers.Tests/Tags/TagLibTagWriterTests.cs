using MediaRenamer.Core.Music;
using MediaRenamer.Providers.Tags;
using MediaRenamer.Providers.Tests.TestHelpers;

namespace MediaRenamer.Providers.Tests.Tags;

public sealed class TagLibTagWriterTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "MediaRenamerTags-" + Guid.NewGuid().ToString("N"));

    public TagLibTagWriterTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static TagEdit Edit(params (TagField Field, string? Value)[] values) => new(values.ToDictionary(v => v.Field, v => v.Value));

    [Fact]
    public void Writes_the_tags_to_an_mp3_without_any()
    {
        var path = SilentAudio.Mp3(Path.Combine(_folder, "01.mp3"));

        new TagLibTagWriter().Write(path, Edit(
            (TagField.Title, "Paranoid Android"), (TagField.Artist, "Radiohead"), (TagField.AlbumArtist, "Radiohead"), (TagField.Album, "OK Computer"),
            (TagField.Track, "2"), (TagField.Disc, "1"), (TagField.DiscCount, "2"), (TagField.Year, "1997"), (TagField.MusicBrainzReleaseId, "b1392450")));

        Assert.Equal(
            new MusicTags("Radiohead", "Radiohead", "OK Computer", "Paranoid Android", 2, 1, 2, 1997, MusicBrainzReleaseId: "b1392450"),
            new TagLibTagReader().Read(path) with { Length = null });
    }

    [Fact]
    public void Writes_the_tags_to_a_flac()
    {
        var path = SilentAudio.Flac(Path.Combine(_folder, "01.flac"));

        new TagLibTagWriter().Write(path, Edit((TagField.Title, "Airbag"), (TagField.Artist, "Radiohead"), (TagField.Track, "1")));

        var tags = new TagLibTagReader().Read(path);
        Assert.Equal(("Airbag", "Radiohead", (int?)1), (tags.Title, tags.Artist, tags.Track));
    }

    [Fact]
    public void Clears_the_fields_set_to_nothing_and_leaves_the_others()
    {
        var path = SilentAudio.Mp3(Path.Combine(_folder, "02.mp3"));
        var writer = new TagLibTagWriter();
        writer.Write(path, Edit((TagField.Title, "Airbag"), (TagField.Album, "OK Computer"), (TagField.Track, "1")));

        writer.Write(path, Edit((TagField.Title, null), (TagField.Track, null)));

        var tags = new TagLibTagReader().Read(path);
        Assert.Equal((null, "OK Computer", (int?)null), (tags.Title, tags.Album, tags.Track));
    }

    [Fact]
    public void A_file_that_is_not_music_fails_with_an_io_error()
    {
        var path = Path.Combine(_folder, "notes.mp3");
        File.WriteAllText(path, "not audio");

        Assert.ThrowsAny<IOException>(() => new TagLibTagWriter().Write(path, Edit((TagField.Title, "x"))));
    }
}
