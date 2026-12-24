using System.Globalization;

namespace MediaRenamer.Core.Music;

/// <summary>
/// Tags to write to one music file: each field listed gets its value, or is cleared when the value is null. Fields not
/// listed are left as they are.
/// </summary>
public sealed record TagEdit(IReadOnlyDictionary<TagField, string?> Values)
{
    /// <summary>"title, track number and artist", for the note on the file.</summary>
    public string Describe()
    {
        var names = Values.Keys.Order().Select(NameOf).Distinct().ToList();
        return names.Count switch
        {
            0 => "nothing",
            1 => names[0],
            _ => $"{string.Join(", ", names[..^1])} and {names[^1]}",
        };
    }

    /// <summary>A number field's value, or null when it is cleared or not a number.</summary>
    public static int? Number(string? value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0 ? n : null;

    private static string NameOf(TagField field) => field switch
    {
        TagField.Title => "title",
        TagField.Artist => "artist",
        TagField.AlbumArtist => "album artist",
        TagField.Album => "album",
        TagField.Track => "track number",
        TagField.Disc or TagField.DiscCount => "disc number",
        TagField.Year => "year",
        _ => "MusicBrainz id",
    };
}
