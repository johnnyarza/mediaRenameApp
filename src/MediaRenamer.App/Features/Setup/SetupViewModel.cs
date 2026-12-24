using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.App.Features.Settings;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.App.Features.Setup;

/// <summary>
/// First-run setup: (1) the TMDB key, required; (2) the library folders, optional.
/// Reuses the same cards as Settings, so whatever is entered here shows up there.
/// </summary>
public sealed partial class SetupViewModel : ObservableObject
{
    private readonly SettingsService _settings;

    public SetupViewModel(SettingsService settings, TmdbKeyViewModel tmdbKey, LibraryViewModel library)
    {
        _settings = settings;
        TmdbKey = tmdbKey;
        Library = library;
        TmdbKey.PropertyChanged += OnTmdbKeyChanged;
    }

    /// <summary>Raised when the user finishes the setup.</summary>
    public event EventHandler? Completed;

    public TmdbKeyViewModel TmdbKey { get; }

    public LibraryViewModel Library { get; }

    /// <summary>Whether the setup still has to be shown.</summary>
    public bool IsNeeded => !_settings.Current.HasCompletedSetup;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void Start()
    {
        _settings.Update(s => s with { HasCompletedSetup = true });
        Completed?.Invoke(this, EventArgs.Empty);
    }

    private bool CanStart() => TmdbKey.HasSavedKey;

    private void OnTmdbKeyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TmdbKeyViewModel.HasSavedKey))
        {
            StartCommand.NotifyCanExecuteChanged();
        }
    }
}
