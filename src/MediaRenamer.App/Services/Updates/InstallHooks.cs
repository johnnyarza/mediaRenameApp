using System.IO;
using System.Security;
using MediaRenamer.App.Services.Explorer;
using MediaRenamer.App.Services.Tray;
using Microsoft.Toolkit.Uwp.Notifications;

namespace MediaRenamer.App.Services.Updates;

/// <summary>What the app sets up outside its install folder, taken away when it is uninstalled (Velopack's hook).</summary>
public static class InstallHooks
{
    /// <summary>
    /// Removes the Explorer menu, Start with Windows and the notification registration. Settings and History in
    /// %AppData%\MediaRenamer stay, in case the app is installed again. Must be quick: Velopack allows 30 seconds.
    /// </summary>
    public static void BeforeUninstall()
    {
        Try(() => ExplorerMenuRegistry.Apply(false, []));
        Try(() => StartWithWindows.Apply(false));
        Try(ToastNotificationManagerCompat.Uninstall);
    }

    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or InvalidOperationException
            or System.Runtime.InteropServices.COMException)
        {
            // Uninstalling goes on: a leftover entry only points at a missing exe.
        }
    }
}
