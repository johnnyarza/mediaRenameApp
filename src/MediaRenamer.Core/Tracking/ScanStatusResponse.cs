namespace MediaRenamer.Core.Tracking;

/// <summary>GET /api/scan: whether a library scan is running and how the last one went.</summary>
/// <param name="LastError">Why the last scan stopped early, or null.</param>
public sealed record ScanStatusResponse(
    bool IsRunning,
    DateTimeOffset? LastStarted,
    DateTimeOffset? LastFinished,
    int? Files,
    int? ShowsRefreshed,
    string? LastError);
