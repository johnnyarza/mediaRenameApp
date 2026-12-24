namespace MediaRenamer.Tracker.Library;

/// <summary>What one scan found.</summary>
public sealed record ScanCounts(int Files, int Changed, int Removed);
