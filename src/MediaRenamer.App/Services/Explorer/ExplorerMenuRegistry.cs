using MediaRenamer.App.Shared;
using MediaRenamer.Core.Integration;
using Microsoft.Win32;

namespace MediaRenamer.App.Services.Explorer;

/// <summary>
/// Writes or removes "Rename with Media Renamer" in Explorer's right-click menu (<see cref="ExplorerMenu"/>), in the
/// user's part of the registry: no administrator needed. Windows 11 shows it under "Show more options".
/// </summary>
public static class ExplorerMenuRegistry
{
    private const string Classes = @"Software\Classes";

    /// <summary>
    /// Removes the entry, then writes it again when <paramref name="enabled"/>: with the exe's current path (the app has no
    /// installer, so it can be moved) and the video file types of the moment.
    /// </summary>
    public static void Apply(bool enabled, IEnumerable<string> videoExtensions)
    {
        using var classes = Registry.CurrentUser.CreateSubKey(Classes);
        Remove(classes);
        if (!enabled || AppExecutable.Path is not { } exe)
        {
            return;
        }

        foreach (var key in ExplorerMenu.Keys(exe, videoExtensions))
        {
            using var verb = classes.CreateSubKey(key.Path);
            verb.SetValue(null, ExplorerMenu.Text);
            verb.SetValue("Icon", ExplorerMenu.IconFor(exe));
            verb.SetValue("MultiSelectModel", "Player"); // Shown for any number of selected files, not only up to 15.
            using var command = verb.CreateSubKey("command");
            command.SetValue(null, key.Command);
        }
    }

    /// <summary>Deletes every key of ours: the folder entries and the one under each file type, with parents left empty.</summary>
    private static void Remove(RegistryKey classes)
    {
        classes.DeleteSubKeyTree(ExplorerMenu.FolderKey, throwOnMissingSubKey: false);
        classes.DeleteSubKeyTree(ExplorerMenu.FolderBackgroundKey, throwOnMissingSubKey: false);

        using var types = classes.OpenSubKey(ExplorerMenu.FileTypesKey, writable: true);
        if (types is null)
        {
            return;
        }

        foreach (var extension in types.GetSubKeyNames())
        {
            using var shell = types.OpenSubKey($@"{extension}\shell", writable: true);
            if (shell?.OpenSubKey(ExplorerMenu.VerbName) is not { } verb)
            {
                continue;
            }

            verb.Dispose();
            shell.DeleteSubKeyTree(ExplorerMenu.VerbName);
            DeleteIfEmpty(types, $@"{extension}\shell");
            DeleteIfEmpty(types, extension);
        }
    }

    private static void DeleteIfEmpty(RegistryKey parent, string name)
    {
        bool empty;
        using (var key = parent.OpenSubKey(name))
        {
            empty = key is { SubKeyCount: 0, ValueCount: 0 };
        }

        if (empty)
        {
            parent.DeleteSubKey(name, throwOnMissingSubKey: false);
        }
    }
}
