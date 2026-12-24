namespace MediaRenamer.Tracker.Data;

/// <summary>A setting changed in the tracker's own UI (later milestones), stored as text.</summary>
public sealed class TrackerSetting
{
    public required string Key { get; set; }

    public string? Value { get; set; }
}
