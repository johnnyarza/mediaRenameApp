using MediaRenamer.Core.Tracking;

namespace MediaRenamer.Tracker.Library;

/// <summary>Shared between the background worker and the API: the scan in progress and the last result.</summary>
public sealed class ScanState
{
    private readonly Lock _lock = new();
    private ScanStatusResponse _status = new(false, null, null, null, null, null);

    public ScanStatusResponse Status
    {
        get
        {
            lock (_lock)
            {
                return _status;
            }
        }
    }

    public void Started(DateTimeOffset at)
    {
        lock (_lock)
        {
            _status = _status with { IsRunning = true, LastStarted = at };
        }
    }

    public void Finished(DateTimeOffset at, int? files, int? showsRefreshed, string? error)
    {
        lock (_lock)
        {
            _status = new ScanStatusResponse(false, _status.LastStarted, at, files, showsRefreshed, error);
        }
    }
}
