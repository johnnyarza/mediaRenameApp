namespace MediaRenamer.Core.Matching;

/// <summary>
/// The files are one part of a TMDB show that another source lists as its own show: AniList's "Bleach: Thousand-Year
/// Blood War" is TMDB's Bleach season 2, and its sequel "The Separation" starts at season 2 episode 14.
/// </summary>
/// <param name="Season">TMDB's season the part is in.</param>
/// <param name="FirstEpisode">TMDB's episode number of the part's episode 1.</param>
/// <param name="Title">The part's name on the other source, for the notes.</param>
/// <param name="Source">The source that lists it ("AniList").</param>
public sealed record ShowPart(int Season, int FirstEpisode, string Title, string Source)
{
    /// <summary>TMDB's episode number of the part's episode <paramref name="number"/>.</summary>
    public int Episode(int number) => FirstEpisode + number - 1;
}
