using MediaRenamer.App.Shared;
using Microsoft.Win32;

namespace MediaRenamer.App.Services.Tray;

/// <summary>"Start with Windows": the per-user Run key starts the app in the tray at sign-in.</summary>
public static class StartWithWindows
{
    /// <summary>The command-line switch that starts the app in the tray, without its window.</summary>
    public const string TraySwitch = "--tray";

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MediaRenamer";

    /// <summary>Adds or removes the app from the Run key; the path is written again each time, so a moved app still starts.</summary>
    public static void Apply(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled && AppExecutable.Path is { } exe)
        {
            key.SetValue(ValueName, $"\"{exe}\" {TraySwitch}");
        }
        else if (key.GetValue(ValueName) is not null)
        {
            key.DeleteValue(ValueName);
        }
    }
}
