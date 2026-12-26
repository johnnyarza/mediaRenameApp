using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using MediaRenamer.Core.Settings;
using MediaRenamer.Core.Tracking;
using MediaRenamer.Providers.Tracker;

namespace MediaRenamer.App.Services.Tracker;

/// <summary>
/// Keeps an eye on the link to the tracker server and the tracker's link to Jellyfin, for the status line at the bottom
/// of the menu and the note in the Move dialog. Checks at start, every few minutes, when the tracker settings change and
/// when the window comes back to the front. Runs on the UI thread.
/// </summary>
public sealed partial class TrackerHealthMonitor : ObservableObject
{
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan FreshFor = TimeSpan.FromMinutes(1);

    private readonly TrackerConnectionStore _store;
    private readonly TrackerClient _client;
    private TrackerSettings _lastSettings;
    private DispatcherTimer? _timer;
    private DateTime _checkedAt = DateTime.MinValue;
    private int _checkVersion;

    public TrackerHealthMonitor(SettingsService settings, TrackerConnectionStore store, TrackerClient client)
    {
        _store = store;
        _client = client;
        _lastSettings = settings.Current.Tracker;
        settings.Changed += (_, current) =>
        {
            if (current.Tracker == _lastSettings)
            {
                return;
            }

            var connectionChanged = current.Tracker.Address != _lastSettings.Address
                || current.Tracker.AccessKeyProtected != _lastSettings.AccessKeyProtected;
            _lastSettings = current.Tracker;
            OnPropertyChanged(nameof(IsShown));
            if (connectionChanged)
            {
                _ = CheckAsync();
            }
        };
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Label), nameof(ToolTip), nameof(IsShown), nameof(IsProblem))]
    private TrackerHealth _health = TrackerHealth.Unknown;

    /// <summary>"Tracker offline": the menu line's text.</summary>
    public string? Label => TrackerHealthText.MenuLabel(Health);

    public string? ToolTip => TrackerHealthText.MenuToolTip(Health);

    /// <summary>The menu line is shown when something is off, unless the user said not to mention a missing tracker.</summary>
    public bool IsShown => Label is not null && (Health != TrackerHealth.NotSetUp || _store.RemindWhenNotSetUp);

    /// <summary>Something that was set up has stopped working: the dot turns amber instead of grey.</summary>
    public bool IsProblem => TrackerHealthText.IsProblem(Health);

    /// <summary>Checks now, then every few minutes.</summary>
    public void Start()
    {
        if (_timer is not null)
        {
            return;
        }

        _timer = new DispatcherTimer { Interval = Every };
        _timer.Tick += (_, _) => _ = CheckAsync();
        _timer.Start();
        _ = CheckAsync();
    }

    /// <summary>Checks again unless the last answer is less than a minute old (the window came back to the front).</summary>
    public void CheckIfStale()
    {
        if (DateTime.UtcNow - _checkedAt > FreshFor)
        {
            _ = CheckAsync();
        }
    }

    /// <summary>Asks the tracker how things stand. Never throws; a slow server counts as unreachable after a few seconds.</summary>
    public async Task<TrackerHealth> CheckAsync(CancellationToken cancellationToken = default)
    {
        var version = ++_checkVersion;
        _checkedAt = DateTime.UtcNow;
        var health = await AskAsync(cancellationToken);
        if (version == _checkVersion)
        {
            Health = health; // An older check that answers late doesn't overwrite a newer one.
        }

        return health;
    }

    private async Task<TrackerHealth> AskAsync(CancellationToken cancellationToken)
    {
        if (TrackerClient.ParseAddress(_store.Address) is not { } address)
        {
            return TrackerHealth.NotSetUp;
        }

        if (_store.AccessKey is not { } key)
        {
            return TrackerHealth.KeyNeeded;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Patience);
        try
        {
            // An outdated tracker comes first: updating it may be what fixes the rest.
            var status = await _client.GetStatusAsync(address, key, timeout.Token);
            if (TrackerApiLevel.IsOutdated(status.ApiLevel))
            {
                return TrackerHealth.TrackerOutdated;
            }

            var jellyfin = await _client.GetJellyfinAsync(address, key, timeout.Token);
            return jellyfin.Connected ? TrackerHealth.Connected : TrackerHealth.JellyfinNotConnected;
        }
        catch (TrackerException ex) when (ex.Kind == TrackerErrorKind.WrongAccessKey)
        {
            return TrackerHealth.KeyNeeded;
        }
        catch (TrackerException)
        {
            return TrackerHealth.Unreachable;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return TrackerHealth.Unreachable;
        }
    }
}
