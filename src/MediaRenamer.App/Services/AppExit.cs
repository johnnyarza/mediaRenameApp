namespace MediaRenamer.App.Services;

/// <summary>Closes the app for real (as Exit in the tray icon's menu does), for a restart to update.</summary>
public sealed class AppExit
{
    /// <summary>Raised to ask the app to close; App handles it.</summary>
    public event Action? Requested;

    public void Exit() => Requested?.Invoke();
}
