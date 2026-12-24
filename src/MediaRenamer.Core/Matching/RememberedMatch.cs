namespace MediaRenamer.Core.Matching;

/// <summary>A show or movie the user chose for files with a given title.</summary>
public sealed record RememberedMatch(MatchKind Kind, int Id);
