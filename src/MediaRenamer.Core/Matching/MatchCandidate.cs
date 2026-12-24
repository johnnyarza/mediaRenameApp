namespace MediaRenamer.Core.Matching;

/// <summary>A search result to choose from: a show or a movie.</summary>
public sealed record MatchCandidate(int Id, string Name, int? Year, string? OriginalName);
