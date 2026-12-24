using MediaRenamer.Core.Library;

namespace MediaRenamer.Core.Settings;

/// <summary>The Jellyfin library folders files are moved into, when to move them, and how.</summary>
public sealed record LibrarySettings
{
    public AfterRenameAction AfterRename { get; init; } = AfterRenameAction.Ask;

    /// <summary>TV library, for example \\nas\Media\TvShows. Null until chosen.</summary>
    public string? TvFolder { get; init; }

    /// <summary>Anime library. Null means anime goes into the TV library.</summary>
    public string? AnimeFolder { get; init; }

    public string? MovieFolder { get; init; }

    /// <summary>Music library, for example \\nas\Media\Music. Null until chosen.</summary>
    public string? MusicFolder { get; init; }

    /// <summary>Subtitles and .nfo files move with their video.</summary>
    public bool MoveSidecars { get; init; } = true;

    /// <summary>After moving, delete the folders the files came from when nothing is left in them.</summary>
    public bool DeleteEmptySourceFolders { get; init; }

    /// <summary>
    /// Files that don't keep a source folder from being deleted, such as ".nfo .jpg": they are set aside with the batch
    /// (History can put them back). Empty: only folders without any file are deleted.
    /// </summary>
    public string LeftoverExtensions { get; init; } = LeftoverFiles.DefaultExtensions;

    public ExistingFileChoice IfFileExists { get; init; } = ExistingFileChoice.Skip;
}
