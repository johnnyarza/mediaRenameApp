namespace MediaRenamer.App.Features.Rename;

/// <summary>Which list a <see cref="RenameViewModel"/> holds: the Rename page's or the Watch folder page's.</summary>
public enum RenameListKind
{
    /// <summary>Files the user drops or chooses.</summary>
    Manual,

    /// <summary>Downloads the watch folder found.</summary>
    Watch,
}
