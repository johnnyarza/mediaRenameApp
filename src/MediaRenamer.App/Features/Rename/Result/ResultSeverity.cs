namespace MediaRenamer.App.Features.Rename.Result;

/// <summary>The colour of the message bar after renaming.</summary>
public enum ResultSeverity
{
    /// <summary>Green: every file was renamed.</summary>
    Success,

    /// <summary>Amber: some files failed.</summary>
    Warning,

    /// <summary>Red: no file was renamed.</summary>
    Error,
}
