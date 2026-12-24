namespace MediaRenamer.Core.Library;

/// <summary>Why a source folder was not deleted after a move.</summary>
public enum LeftFolderReason
{
    /// <summary>Kept on purpose: it still holds files that weren't moved (a sample, a readme), or a new one appeared.</summary>
    StillHasFiles,

    /// <summary>A file in it is open in another program (a torrent app still seeding it, a player).</summary>
    InUse,

    /// <summary>The user may not delete it (permissions on the server, a read-only file).</summary>
    NoPermission,

    /// <summary>It couldn't be read or reached (the network or the server went away).</summary>
    Unreachable,

    /// <summary>It held only leftovers (.nfo, pictures), but they couldn't be set aside.</summary>
    LeftoversNotSetAside,
}
