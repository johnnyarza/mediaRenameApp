using System.Globalization;

namespace MediaRenamer.Core.Metadata;

/// <summary>An id Jellyfin reads from a folder name: "[tmdbid-1396]", "[tvdbid-452595]" or "[imdbid-tt33043892]".</summary>
/// <param name="Kind">"tmdbid", "tvdbid" or "imdbid".</param>
public sealed record FolderId(string Kind, string Value)
{
    public static FolderId Tmdb(int id) => new("tmdbid", id.ToString(CultureInfo.InvariantCulture));

    public static FolderId Tvdb(int id) => new("tvdbid", id.ToString(CultureInfo.InvariantCulture));

    public static FolderId Imdb(string id) => new("imdbid", id.Trim());

    /// <summary>The tag as it goes in a folder name: "[tvdbid-452595]".</summary>
    public string Tag => $"[{Kind}-{Value}]";
}
