namespace MediaRenamer.Core.Renaming;

/// <summary>A piece of a name in a before/after view: <see cref="Changed"/> is struck out before, or marked after.</summary>
public sealed record DiffPart(string Text, bool Changed);
