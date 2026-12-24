namespace MediaRenamer.Core.Metadata;

/// <summary>One season of an <see cref="EpisodeGroup"/>: "Season 17" or "Thousand-Year Blood War".</summary>
/// <param name="Order">Its place in the group (TMDB counts from 0 or from 1).</param>
/// <param name="Episodes">TMDB's season and episode number of each episode, in this part's order.</param>
public sealed record EpisodeGroupPart(string Name, int Order, IReadOnlyList<(int Season, int Episode)> Episodes);
