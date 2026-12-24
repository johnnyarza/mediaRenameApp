namespace MediaRenamer.Core.Settings;

/// <summary>
/// Holds the current settings in memory and saves every change.
/// One instance is shared by the whole app.
/// </summary>
public sealed class SettingsService
{
    private readonly ISettingsStore _store;
    private readonly Lock _lock = new();
    private AppSettings _current;

    public SettingsService(ISettingsStore store)
    {
        _store = store;
        _current = store.Load();
    }

    public AppSettings Current
    {
        get
        {
            lock (_lock)
            {
                return _current;
            }
        }
    }

    public event EventHandler<AppSettings>? Changed;

    /// <summary>Applies a change, saves it, and raises <see cref="Changed"/>.</summary>
    public void Update(Func<AppSettings, AppSettings> change)
    {
        AppSettings updated;
        lock (_lock)
        {
            updated = change(_current);
            if (updated == _current)
            {
                return;
            }

            _store.Save(updated);
            _current = updated;
        }

        Changed?.Invoke(this, updated);
    }
}
