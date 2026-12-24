using System.Globalization;

namespace MediaRenamer.Core.Music;

/// <summary>What writing MusicBrainz's tags to a file would change: the values to write, and the old ones for Undo.</summary>
/// <param name="Write">The fields that differ, with MusicBrainz's values.</param>
/// <param name="Restore">The same fields with the file's values before (null where it had none).</param>
public sealed record TagChange(TagEdit Write, TagEdit Restore)
{
    /// <summary>
    /// The fields whose values differ between the file's tags and the wanted ones; null when they all agree. Text is
    /// compared exactly, so a fix in spelling or case counts. Disc numbers are left alone on an album of one disc unless
    /// the file has one.
    /// </summary>
    public static TagChange? Between(MusicTags now, MusicTags wanted)
    {
        var write = new Dictionary<TagField, string?>();
        var restore = new Dictionary<TagField, string?>();
        var discs = wanted.DiscCount > 1 || now.Disc is not null || now.DiscCount is not null;
        foreach (var field in Enum.GetValues<TagField>())
        {
            if (field is TagField.Disc or TagField.DiscCount && !discs)
            {
                continue;
            }

            var (before, after) = (ValueOf(now, field), ValueOf(wanted, field));
            if (after is not null && !string.Equals(before, after, StringComparison.Ordinal))
            {
                write[field] = after;
                restore[field] = before;
            }
        }

        return write.Count == 0 ? null : new TagChange(new TagEdit(write), new TagEdit(restore));
    }

    private static string? ValueOf(MusicTags tags, TagField field) => field switch
    {
        TagField.Title => tags.Title,
        TagField.Artist => tags.Artist,
        TagField.AlbumArtist => tags.AlbumArtist,
        TagField.Album => tags.Album,
        TagField.Track => Text(tags.Track),
        TagField.Disc => Text(tags.Disc),
        TagField.DiscCount => Text(tags.DiscCount),
        TagField.Year => Text(tags.Year),
        TagField.MusicBrainzReleaseId => tags.MusicBrainzReleaseId,
        _ => null,
    };

    private static string? Text(int? number) => number?.ToString(CultureInfo.InvariantCulture);
}
