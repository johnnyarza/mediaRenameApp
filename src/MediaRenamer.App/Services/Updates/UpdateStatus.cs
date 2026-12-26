namespace MediaRenamer.App.Services.Updates;

public enum UpdateStatus
{
    /// <summary>Not started from an install (F5, or the exe copied by hand): updates don't apply.</summary>
    NotInstalled,

    UpToDate,

    /// <summary>A new version is downloaded: a restart installs it.</summary>
    Ready,

    /// <summary>GitHub couldn't be reached, or the download failed.</summary>
    Failed,
}
