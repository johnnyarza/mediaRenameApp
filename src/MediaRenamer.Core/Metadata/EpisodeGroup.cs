namespace MediaRenamer.Core.Metadata;

/// <summary>
/// Another order of a show's episodes that TMDB keeps (an "episode group"), such as TheTVDB's seasons or the DVD order.
/// Each part is a season of that order, listing TMDB's own episodes in its order.
/// </summary>
/// <param name="Type">TMDB's kind of order: 1 original air date, 2 absolute, 3 DVD, 4 digital, 5 story arc, 6 production, 7 TV.</param>
public sealed record EpisodeGroup(string Id, string Name, int Type, IReadOnlyList<EpisodeGroupPart> Parts)
{
    public const int AbsoluteType = 2;
}
