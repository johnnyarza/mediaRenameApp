using CommunityToolkit.Mvvm.ComponentModel;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.App.Features.Settings;

/// <summary>Settings → Windows integration. Changes are saved at once; the app applies them (tray icon, Run key, Explorer menu).</summary>
public sealed partial class DesktopViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private bool _isLoading;

    public DesktopViewModel(SettingsService settings)
    {
        _settings = settings;
        Load(settings.Current.Desktop);
        settings.Changed += (_, s) => Load(s.Desktop);
    }

    [ObservableProperty]
    private bool _runInTray;

    [ObservableProperty]
    private bool _startWithWindows;

    [ObservableProperty]
    private bool _showNotifications;

    /// <summary>"Rename with Media Renamer" in Explorer's right-click menu.</summary>
    [ObservableProperty]
    private bool _explorerMenu;

    /// <summary>"Off" or what is on, under the section's title.</summary>
    public string Summary => !RunInTray ? "Off: closing the window closes the app"
        : (StartWithWindows, ShowNotifications) switch
        {
            (true, true) => "In the tray, starts with Windows, notifications on",
            (true, false) => "In the tray, starts with Windows",
            (false, true) => "In the tray, notifications on",
            _ => "In the tray",
        };

    partial void OnRunInTrayChanged(bool value) => Save();

    partial void OnStartWithWindowsChanged(bool value) => Save();

    partial void OnShowNotificationsChanged(bool value) => Save();

    partial void OnExplorerMenuChanged(bool value) => Save();

    private void Load(DesktopSettings desktop)
    {
        _isLoading = true;
        RunInTray = desktop.RunInTray;
        StartWithWindows = desktop.StartWithWindows;
        ShowNotifications = desktop.ShowNotifications;
        ExplorerMenu = desktop.ExplorerMenu;
        _isLoading = false;
        OnPropertyChanged(nameof(Summary));
    }

    private void Save()
    {
        OnPropertyChanged(nameof(Summary));
        if (_isLoading)
        {
            return;
        }

        _settings.Update(s => s with
        {
            Desktop = s.Desktop with
            {
                RunInTray = RunInTray,
                StartWithWindows = StartWithWindows,
                ShowNotifications = ShowNotifications,
                ExplorerMenu = ExplorerMenu,
            },
        });
    }
}
