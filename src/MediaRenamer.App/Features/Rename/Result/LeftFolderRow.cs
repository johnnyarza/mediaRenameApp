using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.Core.Library;

namespace MediaRenamer.App.Features.Rename.Result;

/// <summary>A source folder the move didn't delete, as the result summary lists it: what kept it and what to do.</summary>
public sealed partial class LeftFolderRow(LeftFolder folder)
{
    public LeftFolder Folder { get; } = folder;

    public string Name => Path.GetFileName(Folder.Folder) is { Length: > 0 } name ? name : Folder.Folder;

    public string FullPath => Folder.Folder;

    public bool IsProblem => Folder.IsProblem;

    public string Reason => Folder.Reason switch
    {
        LeftFolderReason.StillHasFiles when Folder.CameBack && Folder.FileCount > 0 =>
            $"Came back after Jellyfin's scan and was kept: it holds {Files(Folder.FileCount)} now ({Examples()}).",
        LeftFolderReason.StillHasFiles when Folder.CameBack => "Came back after Jellyfin's scan and was kept: something new is in it.",
        LeftFolderReason.InUse => "Couldn't delete it: a file in it is in use.",
        LeftFolderReason.NoPermission => "Couldn't delete it: you don't have permission, or a file in it is in use.",
        LeftFolderReason.Unreachable => "Couldn't check it: the folder can't be reached.",
        LeftFolderReason.LeftoversNotSetAside => "Kept: its .nfo files and pictures couldn't be set aside.",
        _ when Folder.FileCount == 0 => "Kept: something new appeared in it.",
        _ => $"Kept: it still holds {Files(Folder.FileCount)} ({Examples()}).",
    };

    public string? Hint => Folder.Reason switch
    {
        LeftFolderReason.StillHasFiles when Folder.CameBack =>
            "Open it and check: if nothing in it is needed, delete it in Explorer. The warning goes when the folder does.",
        LeftFolderReason.InUse => "If a torrent app is still seeding it, remove the torrent (keep the files), then press Try again.",
        LeftFolderReason.NoPermission => "Close any program using it and press Try again. If that doesn't help, check the folder's permissions on the server.",
        LeftFolderReason.Unreachable => "Check the connection to the server, then press Try again.",
        LeftFolderReason.LeftoversNotSetAside => "One of them may be open or read-only. Press Try again, or delete the folder in Explorer.",
        _ => null,
    };

    /// <summary>Opens the folder in Explorer; its parent when it has gone since.</summary>
    [RelayCommand]
    private void Open()
    {
        var target = Directory.Exists(FullPath) ? FullPath : Path.GetDirectoryName(FullPath);
        if (target is null || !Directory.Exists(target))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe") { Arguments = $"\"{target}\"", UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            // Explorer didn't start: nothing more to do from here.
        }
    }

    private string Examples()
    {
        var names = string.Join(", ", Folder.Examples ?? []);
        return Folder.FileCount > (Folder.Examples?.Count ?? 0) ? names + ", …" : names;
    }

    private static string Files(int count) => count == 1 ? "1 other file" : $"{count} other files";
}
