namespace MediaRenamer.Core.Settings;

/// <summary>What to do with anime files numbered from the first episode ("Show - 105").</summary>
public enum AbsoluteNumberingMode
{
    /// <summary>Turn "105" into the matching season and episode (S05E12). Best for Jellyfin.</summary>
    ConvertToSeason,

    /// <summary>Keep "105" in the new name.</summary>
    KeepAbsolute,

    /// <summary>Ask once for each show.</summary>
    AskPerShow,
}
