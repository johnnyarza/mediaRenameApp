namespace MediaRenamer.Core.Settings;

/// <summary>What happens once files are renamed.</summary>
public enum AfterRenameAction
{
    /// <summary>Ask whether to move them into the library.</summary>
    Ask,

    /// <summary>Always move them into the library folders.</summary>
    AlwaysMove,

    /// <summary>Leave them where they are.</summary>
    NeverMove,
}
