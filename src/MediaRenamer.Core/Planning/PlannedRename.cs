namespace MediaRenamer.Core.Planning;

/// <summary>One file and the full path it would get.</summary>
public sealed record PlannedRename(string SourcePath, string TargetPath);
