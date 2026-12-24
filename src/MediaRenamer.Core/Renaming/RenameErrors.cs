namespace MediaRenamer.Core.Renaming;

/// <summary>Turns the exceptions of a failed move into words for the result summary.</summary>
public static class RenameErrors
{
    // Windows error codes as they appear in IOException.HResult.
    private const int SharingViolation = unchecked((int)0x80070020);
    private const int LockViolation = unchecked((int)0x80070021);
    private const int FileExists = unchecked((int)0x80070050);
    private const int AlreadyExists = unchecked((int)0x800700B7);
    private const int DiskFull = unchecked((int)0x80070070);
    private const int HandleDiskFull = unchecked((int)0x80070027);

    private const string RetryHint = "Choose Retry failed to try again.";

    /// <summary>True for the exceptions a move can throw; anything else is a bug and isn't caught.</summary>
    public static bool IsExpected(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    /// <returns>What went wrong, and what the user can do about it.</returns>
    public static (string Error, string Hint) Describe(Exception ex) => ex switch
    {
        PathTooLongException => (
            "The new path is too long for Windows.",
            "Use a shorter naming template in Settings, or keep the files in a folder with a shorter path."),
        FileNotFoundException => (
            "The file isn't there any more.",
            "It may have been moved or deleted after it was added to the list."),
        DirectoryNotFoundException => (
            "The folder can't be reached.",
            "Check that the drive or network share is connected. " + RetryHint),
        UnauthorizedAccessException => (
            "Windows didn't allow the change.",
            "The file or folder may be read-only, or you may not have permission to change it."),
        IOException { HResult: SharingViolation or LockViolation } => (
            "The file is open in another program.",
            "Close the program using it (a video player, for example), then choose Retry failed."),
        IOException { HResult: FileExists or AlreadyExists } => (
            "A file with the new name is already in the folder.",
            "Nothing was overwritten. Rename or remove that file, then choose Retry failed."),
        IOException { HResult: DiskFull or HandleDiskFull } => (
            "The disk is full.",
            "Free some space, then choose Retry failed."),
        _ => (ex.Message, RetryHint),
    };
}
