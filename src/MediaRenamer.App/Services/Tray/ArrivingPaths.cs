namespace MediaRenamer.App.Services.Tray;

/// <summary>
/// What later starts hand to the running copy (<see cref="SingleInstance"/>). Explorer starts one copy per selected file,
/// so arrivals close together are gathered into one batch; and they wait until the app is ready to take them.
/// A start without paths (a shortcut while the app is in the tray) still arrives, with an empty list: show the window.
/// </summary>
public sealed class ArrivingPaths : IDisposable
{
    private static readonly TimeSpan Gather = TimeSpan.FromMilliseconds(300);

    private readonly Lock _lock = new();
    private readonly List<string> _paths = [];
    private readonly Timer _timer;
    private Action<IReadOnlyList<string>>? _deliver;
    private bool _waiting;

    public ArrivingPaths() => _timer = new Timer(_ => Flush());

    /// <summary>One later start's command line (on a background thread).</summary>
    public void Add(IReadOnlyList<string> paths)
    {
        lock (_lock)
        {
            _paths.AddRange(paths);
            _waiting = true;
            _timer.Change(Gather, Timeout.InfiniteTimeSpan); // Each arrival waits a little longer for the next.
        }
    }

    /// <summary>From now on batches go to <paramref name="deliver"/> (on a background thread); any already waiting go now.</summary>
    public void DeliverTo(Action<IReadOnlyList<string>> deliver)
    {
        lock (_lock)
        {
            _deliver = deliver;
        }

        Flush();
    }

    public void Dispose() => _timer.Dispose();

    private void Flush()
    {
        Action<IReadOnlyList<string>> deliver;
        List<string> batch;
        lock (_lock)
        {
            if (_deliver is null || !_waiting)
            {
                return;
            }

            deliver = _deliver;
            batch = [.. _paths.Distinct(StringComparer.OrdinalIgnoreCase)];
            _paths.Clear();
            _waiting = false;
        }

        deliver(batch);
    }
}
