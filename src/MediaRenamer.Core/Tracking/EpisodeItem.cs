namespace MediaRenamer.Core.Tracking;

/// <summary>One episode and where it stands (show detail, missing and upcoming lists).</summary>
/// <param name="FileName">The linked file's name, or null.</param>
/// <param name="InJellyfin">Matched to a Jellyfin item, so watched ticks reach Jellyfin.</param>
/// <param name="PosterUrl">The show's poster, for lists of episodes from several shows.</param>
/// <param name="Library">The show's library kind ("Tv", "Anime").</param>
public sealed record EpisodeItem(
    int Id,
    int SeriesId,
    string SeriesTitle,
    int Season,
    int Number,
    string Title,
    DateOnly? AirDate,
    EpisodeState State,
    bool Watched,
    string? FileName = null,
    bool InJellyfin = false,
    string? PosterUrl = null,
    string? Library = null);
