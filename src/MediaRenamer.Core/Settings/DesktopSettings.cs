namespace MediaRenamer.Core.Settings;

/// <summary>Settings → Windows integration: how the desktop app runs in the background and joins Explorer.</summary>
public sealed record DesktopSettings
{
    /// <summary>Closing the window keeps the app running in the system tray.</summary>
    public bool RunInTray { get; init; }

    /// <summary>The app starts with Windows, in the tray (only with <see cref="RunInTray"/>).</summary>
    public bool StartWithWindows { get; init; }

    /// <summary>Windows notifications for the tracker's notifications (only with <see cref="RunInTray"/>).</summary>
    public bool ShowNotifications { get; init; } = true;

    /// <summary>"Rename with Media Renamer" in Explorer's right-click menu, for folders and video files.</summary>
    public bool ExplorerMenu { get; init; }

    /// <summary>The newest tracker notification already shown or skipped; 0 before the first look.</summary>
    public int LastNotificationId { get; init; }
}
