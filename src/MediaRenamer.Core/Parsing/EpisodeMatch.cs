namespace MediaRenamer.Core.Parsing;

/// <summary>Where an episode marker was found in the name, and what it means.</summary>
/// <param name="Index">Start of the marker: the title is the text before it.</param>
/// <param name="Length">Length of the marker: an episode title may follow it.</param>
internal sealed record EpisodeMatch(
    int Index,
    int Length,
    int? Season,
    IReadOnlyList<int> Episodes,
    EpisodeNumbering Numbering,
    ParseConfidence Confidence,
    int Version = 1);
