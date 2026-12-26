using System.IO;
using MediaRenamer.Core;
using Microsoft.Extensions.Logging;

namespace MediaRenamer.App.Features.Tracking;

/// <summary>
/// The folder the tracker page's browser keeps its cookies in (the tracker sign-in lasts 30 days). Moves the data from
/// where older versions kept it, so the sign-in is kept and the installer finds no leftover app folder.
/// </summary>
public static class BrowserDataFolder
{
    public static string Prepare(ILogger log) => Prepare(AppPaths.OldBrowserDirectory, AppPaths.BrowserDirectory, log);

    public static string Prepare(string oldFolder, string folder, ILogger log)
    {
        try
        {
            if (Directory.Exists(oldFolder) && !Directory.Exists(folder))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(folder)!);
                Directory.Move(oldFolder, folder);
                log.LogInformation("Moved the tracker page's browser data to {Folder}", folder);
            }

            RemoveIfEmpty(Path.GetDirectoryName(oldFolder)!);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The old data stays where it is; the browser starts signed out.
            log.LogWarning(ex, "Couldn't move the tracker page's browser data from {Old}", oldFolder);
        }

        return folder;
    }

    // An empty app folder left by an older version makes the installer think the app is installed already.
    private static void RemoveIfEmpty(string folder)
    {
        if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
        {
            Directory.Delete(folder);
        }
    }
}
