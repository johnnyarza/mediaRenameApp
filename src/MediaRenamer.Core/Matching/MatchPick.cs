namespace MediaRenamer.Core.Matching;

/// <summary>The search result chosen for a group of files.</summary>
/// <param name="IsSure">
/// True when the name matches exactly and nothing else could fit. When false the files are shown with
/// the "Check" status, so the user can confirm the show or change it.
/// </param>
public sealed record MatchPick(MatchCandidate Candidate, bool IsSure);
