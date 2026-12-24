namespace MediaRenamer.Core.Matching;

/// <summary>A show or movie found with help after the plain TMDB search found nothing sure.</summary>
/// <param name="Source">The source that gave the other title or id ("TVmaze", "AniList"); null when TMDB found it under another spelling.</param>
/// <param name="OnTmdb">
/// False when TMDB doesn't have the show: <paramref name="Match"/> then carries the source's own id, and the show is named
/// from that source's episode list (an <see cref="Metadata.IEpisodeSource"/>).
/// </param>
public sealed record FoundThrough<T>(T Match, string? Source, bool OnTmdb = true)
{
    /// <summary>The files are a part of the TMDB show that the source lists as its own entry (AniList's sequels).</summary>
    public ShowPart? Part { get; init; }
}
