using MediaRenamer.Core.Music;
using TagLib;

namespace MediaRenamer.Providers.Tags;

/// <summary>Reads music tags with TagLib# (ID3, FLAC and Ogg comments, MP4 atoms).</summary>
public sealed class TagLibTagReader : IMusicTagReader
{
    public MusicTags Read(string path)
    {
        try
        {
            using var file = TagLib.File.Create(path);
            var tag = file.Tag;
            return new MusicTags(
                Text(tag.FirstPerformer),
                Text(tag.FirstAlbumArtist),
                Text(tag.Album),
                Text(tag.Title),
                Number(tag.Track),
                Number(tag.Disc),
                Number(tag.DiscCount),
                Number(tag.Year),
                IsCompilation(file),
                Text(tag.MusicBrainzReleaseId),
                tag.Pictures.Length > 0,
                file.Properties?.Duration is { TotalSeconds: > 0 } length ? length : null);
        }
        catch (Exception ex) when (IsUnreadable(ex))
        {
            return MusicTags.Empty;
        }
    }

    public AlbumCover? ReadCover(string path)
    {
        try
        {
            using var file = TagLib.File.Create(path);
            var pictures = file.Tag.Pictures;
            var picture = pictures.FirstOrDefault(p => p.Type == PictureType.FrontCover) ?? pictures.FirstOrDefault();
            return picture is { Data.Count: > 0 } ? new AlbumCover(picture.Data.Data, picture.MimeType ?? "image/jpeg") : null;
        }
        catch (Exception ex) when (IsUnreadable(ex))
        {
            return null;
        }
    }

    private static bool IsCompilation(TagLib.File file) =>
        (file.GetTag(TagTypes.Id3v2) as TagLib.Id3v2.Tag)?.IsCompilation == true
        || (file.GetTag(TagTypes.Apple) as TagLib.Mpeg4.AppleTag)?.IsCompilation == true
        || (file.GetTag(TagTypes.Xiph) as TagLib.Ogg.XiphComment)?.IsCompilation == true;

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static int? Number(uint value) => value == 0 ? null : (int)value;

    private static bool IsUnreadable(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or CorruptFileException or UnsupportedFormatException;
}
