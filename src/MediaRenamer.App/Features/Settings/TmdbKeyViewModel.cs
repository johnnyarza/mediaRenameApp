using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.App.Services.Metadata;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Providers.Tmdb;
using Wpf.Ui.Controls;

namespace MediaRenamer.App.Features.Settings;

/// <summary>The "TMDB API key" card in Settings: enter, check and save the key.</summary>
public sealed partial class TmdbKeyViewModel : ObservableObject
{
    /// <summary>The page on themoviedb.org where users find their API key.</summary>
    public const string ApiSettingsUrl = "https://www.themoviedb.org/settings/api";

    private readonly TmdbKeyStore _store;
    private readonly TmdbClient _client;

    public TmdbKeyViewModel(TmdbKeyStore store, TmdbClient client)
    {
        _store = store;
        _client = client;
        _key = store.Key ?? string.Empty;
        _hasSavedKey = store.Key is not null;
    }

    public Uri ApiSettingsUri { get; } = new(ApiSettingsUrl);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _key;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    private bool _hasSavedKey;

    [ObservableProperty]
    private bool _isStatusOpen;

    [ObservableProperty]
    private string _statusTitle = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private InfoBarSeverity _statusSeverity;

    /// <summary>Line under the card title.</summary>
    public string Summary => HasSavedKey
        ? "Saved. Used to look up episode titles and movie years."
        : "Not set. Needed to look up episode titles and movie years.";

    /// <summary>Checks the key with TMDB, then saves it. A key TMDB rejects is not saved.</summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        var key = Key.Trim();
        try
        {
            await _client.TestKeyAsync(key, cancellationToken);
            _store.Save(key);
            ShowStatus(InfoBarSeverity.Success, "Key saved", "TMDB accepted the key.");
        }
        catch (MetadataException ex) when (ex.Kind == MetadataErrorKind.InvalidKey)
        {
            ShowStatus(InfoBarSeverity.Error, "Key not saved",
                "TMDB didn't accept this key. Copy the API key (or the API read access token) from your TMDB account and try again.");
        }
        catch (MetadataException ex)
        {
            // TMDB couldn't be reached: keep the key so the user isn't blocked, but say it wasn't checked.
            _store.Save(key);
            ShowStatus(InfoBarSeverity.Warning, "Key saved without checking", ex.Message);
        }

        HasSavedKey = _store.Key is not null;
    }

    private bool CanSave() => !string.IsNullOrWhiteSpace(Key);

    [RelayCommand]
    private void Remove()
    {
        _store.Save(null);
        Key = string.Empty;
        HasSavedKey = false;
        ShowStatus(InfoBarSeverity.Informational, "Key removed", "Enter a key again to look up titles.");
    }

    private void ShowStatus(InfoBarSeverity severity, string title, string message)
    {
        StatusSeverity = severity;
        StatusTitle = title;
        StatusMessage = message;
        IsStatusOpen = true;
    }
}
