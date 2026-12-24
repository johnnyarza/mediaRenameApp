using MediaRenamer.Core.Music;
using TagLib;

namespace MediaRenamer.Providers.Tags;

/// <summary>Writes music tags with TagLib# (ID3v2, FLAC and Ogg comments, MP4 atoms).</summary>
public sealed class TagLibTagWriter : IMusicTagWriter
{
    public void Write(string path, TagEdit edit)
    {
        try
        {
            using var file = TagLib.File.Create(path);
            if (file is TagLib.Mpeg.AudioFile)
            {
                file.GetTag(TagTypes.Id3v2, create: true); // An MP3 without tags gets an ID3v2 tag, which every player reads.
            }

            var tag = file.Tag;
            foreach (var (field, value) in edit.Values)
            {
                Set(tag, field, value);
            }

            file.Save();
        }
        catch (Exception ex) when (ex is CorruptFileException or UnsupportedFormatException)
        {
            throw new IOException($"Its tags couldn't be written: {ex.Message}", ex);
        }
    }

    private static void Set(Tag tag, TagField field, string? value)
    {
        var number = (uint)(TagEdit.Number(value) ?? 0); // 0 clears a number.
        switch (field)
        {
            case TagField.Title:
                tag.Title = value;
                break;
            case TagField.Artist:
                tag.Performers = value is null ? [] : [value];
                break;
            case TagField.AlbumArtist:
                tag.AlbumArtists = value is null ? [] : [value];
                break;
            case TagField.Album:
                tag.Album = value;
                break;
            case TagField.Track:
                tag.Track = number;
                break;
            case TagField.Disc:
                tag.Disc = number;
                break;
            case TagField.DiscCount:
                tag.DiscCount = number;
                break;
            case TagField.Year:
                tag.Year = number;
                break;
            case TagField.MusicBrainzReleaseId:
                tag.MusicBrainzReleaseId = value;
                break;
        }
    }
}
