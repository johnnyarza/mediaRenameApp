using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.Core.Settings;
using Microsoft.Win32;

namespace MediaRenamer.App.Features.Settings;

/// <summary>Settings → Watch folder. Changes are saved at once; the watcher picks them up straight away.</summary>
public sealed partial class WatchViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private bool _isLoading;

    public WatchViewModel(SettingsService settings)
    {
        _settings = settings;
        Load(settings.Current);
        settings.Changed += (_, s) => Load(s);
    }

    [ObservableProperty]
    private bool _enabled;

    /// <summary>Rename and move Ready files without asking.</summary>
    [ObservableProperty]
    private bool _autoRename;

    /// <summary>Whether the app keeps running after its window is closed (Settings → Windows integration).</summary>
    [ObservableProperty]
    private bool _runsInTray;

    public ObservableCollection<string> Folders { get; } = [];

    public bool HasFolders => Folders.Count > 0;

    /// <summary>Under the section's title.</summary>
    public string Summary => (Enabled, Folders.Count) switch
    {
        (false, _) => "Off",
        (true, 0) => "On, but no folder chosen yet",
        (true, 1) => $"Watching {Folders[0]}{AutoSuffix}",
        (true, var n) => $"Watching {n} folders{AutoSuffix}",
    };

    private string AutoSuffix => AutoRename ? ", renaming and moving automatically" : string.Empty;

    partial void OnEnabledChanged(bool value) => Save();

    partial void OnAutoRenameChanged(bool value) => Save();

    [RelayCommand]
    private void AddFolder()
    {
        var dialog = new OpenFolderDialog { Title = "Choose a folder where downloads arrive" };
        if (dialog.ShowDialog() == true && !Folders.Contains(dialog.FolderName, StringComparer.OrdinalIgnoreCase))
        {
            Folders.Add(dialog.FolderName);
            Save();
        }
    }

    [RelayCommand]
    private void RemoveFolder(string? folder)
    {
        if (folder is not null && Folders.Remove(folder))
        {
            Save();
        }
    }

    private void Load(AppSettings settings)
    {
        _isLoading = true;
        Enabled = settings.Watch.Enabled;
        AutoRename = settings.Watch.AutoRename;
        RunsInTray = settings.Desktop.RunInTray;
        if (!settings.Watch.Folders.SequenceEqual(Folders))
        {
            Folders.Clear();
            foreach (var folder in settings.Watch.Folders)
            {
                Folders.Add(folder);
            }
        }

        _isLoading = false;
        Refresh();
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(HasFolders));
    }

    private void Save()
    {
        Refresh();
        if (_isLoading)
        {
            return;
        }

        _settings.Update(s => s with { Watch = s.Watch with { Enabled = Enabled, AutoRename = AutoRename, Folders = [.. Folders] } });
    }
}
