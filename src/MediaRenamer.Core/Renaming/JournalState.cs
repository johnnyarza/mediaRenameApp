namespace MediaRenamer.Core.Renaming;

/// <summary>How a rename batch ended.</summary>
public enum JournalState
{
    /// <summary>Files are being renamed. Still set at startup means the app closed in the middle.</summary>
    InProgress,

    /// <summary>Every file has its new name.</summary>
    Done,

    /// <summary>Some files were renamed and some failed.</summary>
    PartlyDone,

    /// <summary>No file was renamed.</summary>
    Failed,

    /// <summary>The app closed in the middle; at the next start, files still on temporary names were put back.</summary>
    Interrupted,
}
