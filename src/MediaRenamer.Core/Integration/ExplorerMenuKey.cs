namespace MediaRenamer.Core.Integration;

/// <summary>One "Rename with Media Renamer" registry key.</summary>
/// <param name="Path">Under <c>HKEY_CURRENT_USER\Software\Classes</c>, ending with the verb's key.</param>
/// <param name="Command">The command line Explorer runs, in the key's "command" sub-key.</param>
public sealed record ExplorerMenuKey(string Path, string Command);
