namespace MediaRenamer.Core;

/// <summary>
/// Where the app keeps its own files (settings, cache, rename history).
/// </summary>
public static class AppPaths
{
    /// <summary>Set this environment variable to run the app with a separate data folder, for example to try the first-run setup.</summary>
    public const string DataDirectoryVariable = "MEDIARENAMER_DATA_DIR";

    /// <summary>%AppData%\MediaRenamer on Windows, unless <see cref="DataDirectoryVariable"/> points elsewhere.</summary>
    public static string DataDirectory { get; } =
        Environment.GetEnvironmentVariable(DataDirectoryVariable) is { Length: > 0 } custom
            ? Path.GetFullPath(custom)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MediaRenamer");

    public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");

    /// <summary>Saved metadata responses (TMDB), so the same show isn't downloaded again.</summary>
    public static string CacheDirectory => Path.Combine(DataDirectory, "cache");

    /// <summary>Shows and movies the user chose for a title, so they are matched straight away next time.</summary>
    public static string MatchesFile => Path.Combine(DataDirectory, "matches.json");

    /// <summary>Files the watch folder has already handed over, so none is handled twice.</summary>
    public static string WatchFile => Path.Combine(DataDirectory, "watch.json");

    /// <summary>The app's log, one file a day: errors, failed files, crashes.</summary>
    public static string LogDirectory => Path.Combine(DataDirectory, "logs");

    /// <summary>One journal per rename batch, written before any file is touched (used to recover and to undo).</summary>
    public static string HistoryDirectory => Path.Combine(DataDirectory, "history");

    /// <summary>
    /// The tracker page's browser data (cookies, cache): %LocalAppData%\MediaRenamer.WebView2, or a WebView2 folder in
    /// a custom data folder. Never %LocalAppData%\MediaRenamer: the installer puts the app there and takes that folder
    /// for an existing install, and uninstalling deletes it.
    /// </summary>
    public static string BrowserDirectory { get; } =
        Environment.GetEnvironmentVariable(DataDirectoryVariable) is { Length: > 0 }
            ? Path.Combine(DataDirectory, "WebView2")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MediaRenamer.WebView2");

    /// <summary>Where the browser data was kept up to 1.0.0-beta.2, inside what became the install folder.</summary>
    public static string OldBrowserDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MediaRenamer", "WebView2");
}
