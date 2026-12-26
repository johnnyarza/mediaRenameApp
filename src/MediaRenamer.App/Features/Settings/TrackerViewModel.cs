using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.App.Services.Tracker;
using MediaRenamer.Core.Tracking;
using MediaRenamer.Providers.Tracker;
using Wpf.Ui.Controls;

namespace MediaRenamer.App.Features.Settings;

/// <summary>The "Tracker server" card in Settings: the address and access key of the server on the NAS.</summary>
public sealed partial class TrackerViewModel : ObservableObject
{
    private readonly TrackerConnectionStore _store;
    private readonly TrackerClient _client;
    private readonly TrackerHealthMonitor _health;

    public TrackerViewModel(TrackerConnectionStore store, TrackerClient client, TrackerHealthMonitor health)
    {
        _store = store;
        _client = client;
        _health = health;
        // "Don't remind me" in the Move dialog changes the same setting.
        health.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TrackerHealthMonitor.IsShown))
            {
                OnPropertyChanged(nameof(RemindWhenNotSetUp));
            }
            else if (e.PropertyName == nameof(TrackerHealthMonitor.Health))
            {
                OnPropertyChanged(nameof(HealthTitle));
                OnPropertyChanged(nameof(HealthNote));
                OnPropertyChanged(nameof(HasHealthNote));
                OnPropertyChanged(nameof(Summary));
            }
        };
        _address = store.Address ?? string.Empty;
        _accessKey = store.AccessKey ?? string.Empty;
        _hasSavedServer = store.Address is not null;
        _jellyfinAddress = TrackerClient.ParseAddress(store.Address) is { } server ? $"http://{server.Host}:8096" : string.Empty;
        if (_hasSavedServer)
        {
            LoadJellyfinCommand.Execute(null);
        }
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _address;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _accessKey;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    [NotifyCanExecuteChangedFor(nameof(ConnectJellyfinCommand))]
    private bool _hasSavedServer;

    [ObservableProperty]
    private bool _isStatusOpen;

    [ObservableProperty]
    private string _statusTitle = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private InfoBarSeverity _statusSeverity;

    /// <summary>Without a server: whether the menu and the Move dialog mention it ("Don't remind me" turns it off).</summary>
    public bool RemindWhenNotSetUp
    {
        get => _store.RemindWhenNotSetUp;
        set => _store.RemindWhenNotSetUp = value;
    }

    /// <summary>Line under the card title: says the problem when the menu line does.</summary>
    public string Summary => !HasSavedServer
        ? "Not set. Optional: the server on your NAS that keeps track of your library."
        : HasHealthNote ? $"{HealthTitle} ({_store.Address})."
        : $"Connected to {_store.Address}.";

    /// <summary>"Tracker needs updating": the title of the note at the top of the card, as in the menu.</summary>
    public string? HealthTitle => TrackerHealthText.MenuLabel(_health.Health);

    /// <summary>What is wrong with the saved server and what to do, while the menu line shows a problem.</summary>
    public string? HealthNote => HasSavedServer ? TrackerHealthText.SettingsNote(_health.Health) : null;

    public bool HasHealthNote => HealthNote is not null;

    /// <summary>Asks the tracker again now, after fixing something on the server.</summary>
    [RelayCommand]
    private Task CheckHealthAsync(CancellationToken cancellationToken) => _health.CheckAsync(cancellationToken);

    /// <summary>Asks the server for its status, then saves. A key the server rejects is not saved.</summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        if (TrackerClient.ParseAddress(Address) is not { } address)
        {
            ShowStatus(InfoBarSeverity.Error, "Not saved", "Enter an address like http://192.168.1.50:8085.");
            return;
        }

        var addressText = address.ToString().TrimEnd('/');
        var key = AccessKey.Trim();
        try
        {
            var status = await _client.GetStatusAsync(address, key, cancellationToken);
            _store.Save(addressText, key);
            var problems = status.LibraryRoots.Any(r => !r.Exists) || !status.TmdbConfigured || TrackerApiLevel.IsOutdated(status.ApiLevel);
            ShowStatus(problems ? InfoBarSeverity.Warning : InfoBarSeverity.Success,
                problems ? "Saved, but check the server" : "Connected", Describe(status));
            HasSavedServer = true;
            await LoadJellyfinAsync(cancellationToken);
        }
        catch (TrackerException ex) when (ex.Kind == TrackerErrorKind.WrongAccessKey)
        {
            ShowStatus(InfoBarSeverity.Error, "Not saved", ex.Message);
        }
        catch (TrackerException ex)
        {
            // The NAS may just be asleep: keep the settings so the user isn't blocked, but say they weren't checked.
            _store.Save(addressText, key);
            ShowStatus(InfoBarSeverity.Warning, "Saved without checking", ex.Message);
        }

        Address = addressText;
        HasSavedServer = _store.Address is not null;
        OnPropertyChanged(nameof(Summary));
    }

    private bool CanSave() => !string.IsNullOrWhiteSpace(Address) && !string.IsNullOrWhiteSpace(AccessKey);

    // Jellyfin: the server signs in and keeps the token; the password only passes through.

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectJellyfinCommand))]
    private string _jellyfinAddress;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectJellyfinCommand))]
    private string _jellyfinUserName = string.Empty;

    [ObservableProperty]
    private string _jellyfinPassword = string.Empty;

    [ObservableProperty]
    private bool _isJellyfinConnected;

    [ObservableProperty]
    private string _jellyfinSummary = "Not connected.";

    /// <summary>Asks the server whether it is signed in to Jellyfin.</summary>
    [RelayCommand]
    private async Task LoadJellyfinAsync(CancellationToken cancellationToken)
    {
        if (Connection() is not { } server)
        {
            return;
        }

        try
        {
            ApplyJellyfin(await _client.GetJellyfinAsync(server.Address, server.Key, cancellationToken));
        }
        catch (TrackerException ex)
        {
            JellyfinSummary = ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(CanConnectJellyfin))]
    private async Task ConnectJellyfinAsync(CancellationToken cancellationToken)
    {
        if (Connection() is not { } server)
        {
            return;
        }

        try
        {
            var request = new JellyfinConnectRequest(JellyfinAddress.Trim(), JellyfinUserName.Trim(), JellyfinPassword);
            var status = await _client.ConnectJellyfinAsync(server.Address, server.Key, request, cancellationToken);
            JellyfinPassword = string.Empty;
            ApplyJellyfin(status);
            _ = _health.CheckAsync(CancellationToken.None);
            ShowStatus(status.IsAdmin ? InfoBarSeverity.Success : InfoBarSeverity.Warning, "Connected to Jellyfin", status.IsAdmin
                ? "Watched state is synced every 15 minutes and kept when you rename files in the library."
                : "Watched state is synced every 15 minutes. Sign in with a Jellyfin administrator so the tracker can start a Jellyfin scan after renames.");
        }
        catch (TrackerException ex)
        {
            ShowStatus(InfoBarSeverity.Error, "Not connected to Jellyfin", ex.Message);
        }
    }

    private bool CanConnectJellyfin() =>
        HasSavedServer && !string.IsNullOrWhiteSpace(JellyfinAddress) && !string.IsNullOrWhiteSpace(JellyfinUserName);

    [RelayCommand]
    private async Task DisconnectJellyfinAsync(CancellationToken cancellationToken)
    {
        if (Connection() is not { } server)
        {
            return;
        }

        try
        {
            await _client.DisconnectJellyfinAsync(server.Address, server.Key, cancellationToken);
            ApplyJellyfin(new JellyfinStatusResponse(false, null, null, false, null, null));
            _ = _health.CheckAsync(CancellationToken.None);
            ShowStatus(InfoBarSeverity.Informational, "Disconnected from Jellyfin", "The tracker no longer reads or writes watched state.");
        }
        catch (TrackerException ex)
        {
            ShowStatus(InfoBarSeverity.Error, "Still connected to Jellyfin", ex.Message);
        }
    }

    private (Uri Address, string Key)? Connection() =>
        TrackerClient.ParseAddress(_store.Address) is { } address && _store.AccessKey is { } key ? (address, key) : null;

    private void ApplyJellyfin(JellyfinStatusResponse status)
    {
        IsJellyfinConnected = status.Connected;
        if (status.Address is { } address)
        {
            JellyfinAddress = address.TrimEnd('/');
        }

        if (status.UserName is { } userName)
        {
            JellyfinUserName = userName;
        }

        var lastSync = status.LastError is { } error ? $" Last sync failed: {error}"
            : status.LastSync is { } at ? $" Last sync at {at.ToLocalTime():t}."
            : string.Empty;
        var version = JellyfinSupport.Describe(status.Version) is { } fit ? $" {fit}" : string.Empty;
        JellyfinSummary = status.Connected
            ? $"Connected as {status.UserName}{(status.IsAdmin ? " (administrator)" : string.Empty)}.{version}{lastSync}"
            : $"Not connected. The tracker works with {JellyfinSupport.Range}.";
    }

    [RelayCommand]
    private void Remove()
    {
        _store.Save(null, null);
        Address = string.Empty;
        AccessKey = string.Empty;
        HasSavedServer = false;
        ShowStatus(InfoBarSeverity.Informational, "Server removed", "The app works the same without it.");
    }

    private static string Describe(StatusResponse status)
    {
        var text = new StringBuilder($"Tracker {status.Version}. ");
        if (TrackerApiLevel.IsOutdated(status.ApiLevel))
        {
            text.Append($"It is older than this version of the app, so some things may not work. {TrackerApiLevel.HowToUpdate} ");
        }

        text.Append(status.TmdbConfigured ? "TMDB key set. " : "No TMDB key on the server (set TMDB_API_KEY in .env). ");
        if (status.LibraryRoots.Count == 0)
        {
            text.Append("No library folders set (Tracker__TvFolder and the others in docker-compose.yml). ");
        }

        foreach (var root in status.LibraryRoots)
        {
            var kind = root.Kind == "Tv" ? "TV shows" : root.Kind;
            text.Append($"{kind}: {root.Path} {(root.Exists ? "found" : "not found, check the volume in docker-compose.yml")}. ");
        }

        return text.ToString().TrimEnd();
    }

    private void ShowStatus(InfoBarSeverity severity, string title, string message)
    {
        StatusSeverity = severity;
        StatusTitle = title;
        StatusMessage = message;
        IsStatusOpen = true;
    }
}
