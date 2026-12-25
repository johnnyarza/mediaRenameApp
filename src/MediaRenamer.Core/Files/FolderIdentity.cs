using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace MediaRenamer.Core.Files;

/// <summary>
/// Tells whether two paths are the same folder even when they are written differently: <c>\\nas\Downloads</c>
/// and <c>\\192.168.1.50\Downloads</c>, a mapped drive, a junction. First by the text; then, on Windows, by the
/// volume and file id the disk or server gives the folder (Samba gives them from the inode). A path that can't be
/// opened, or a server that gives no id, only matches by its text.
/// </summary>
public static class FolderIdentity
{
    /// <summary>True when <paramref name="path"/> is <paramref name="folder"/> or a file or folder inside it.</summary>
    public static bool IsSameOrInside(string path, string folder)
    {
        var a = Trim(path);
        var b = Trim(folder);
        if (b.Length == 0 || a.Length == 0)
        {
            return false;
        }

        if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)
            || a.StartsWith(b + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (IdOf(b) is not { } id)
        {
            return false;
        }

        for (var dir = a; !string.IsNullOrEmpty(dir); dir = Path.GetDirectoryName(dir))
        {
            if (IdOf(dir) == id)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when the two paths are the same folder.</summary>
    public static bool IsSame(string a, string b)
    {
        var x = Trim(a);
        var y = Trim(b);
        if (x.Length == 0 || y.Length == 0)
        {
            return false;
        }

        return string.Equals(x, y, StringComparison.OrdinalIgnoreCase) || (IdOf(x) is { } id && IdOf(y) == id);
    }

    /// <summary>The ids of the folder and of every folder above it: a folder with one of these is it or holds it.</summary>
    public static IReadOnlySet<Id> SelfAndParents(string folder)
    {
        var ids = new HashSet<Id>();
        for (var dir = Trim(folder); !string.IsNullOrEmpty(dir); dir = Path.GetDirectoryName(dir))
        {
            if (IdOf(dir) is { } id)
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    /// <summary>The folder's volume and file id; null when it can't be opened, off Windows, or the server gives none.</summary>
    public static Id? IdOf(string path)
    {
        if (!OperatingSystem.IsWindows() || path.Length == 0)
        {
            return null;
        }

        using var handle = CreateFileW(path, 0, ShareAll, IntPtr.Zero, OpenExisting, BackupSemantics, IntPtr.Zero);
        if (handle.IsInvalid || !GetFileInformationByHandle(handle, out var info))
        {
            return null;
        }

        var index = ((ulong)info.FileIndexHigh << 32) | info.FileIndexLow;
        return index == 0 ? null : new Id(info.VolumeSerialNumber, index);
    }

    private static string Trim(string path) => Path.TrimEndingDirectorySeparator(path.Trim());

    /// <summary>A folder's volume serial number and file index.</summary>
    public readonly record struct Id(uint Volume, ulong Index);

    private const uint ShareAll = 0x7; // Read, write and delete: never in the way of anyone.
    private const uint OpenExisting = 3;
    private const uint BackupSemantics = 0x02000000; // Needed to open a folder.

    [StructLayout(LayoutKind.Sequential, Pack = 4)] // FILETIME is two 32-bit halves: 4-byte aligned.
    private struct ByHandleFileInformation
    {
        public uint FileAttributes;
        public long CreationTime;
        public long LastAccessTime;
        public long LastWriteTime;
        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(
        string fileName, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle file, out ByHandleFileInformation information);
}
