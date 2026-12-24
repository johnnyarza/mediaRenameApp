namespace MediaRenamer.Core.Settings;

public sealed record AnimeSettings
{
    public AbsoluteNumberingMode AbsoluteNumbering { get; init; } = AbsoluteNumberingMode.ConvertToSeason;

    /// <summary>When two copies of the same episode are added, keep the v2 / REPACK one.</summary>
    public bool PreferNewerVersions { get; init; } = true;
}
