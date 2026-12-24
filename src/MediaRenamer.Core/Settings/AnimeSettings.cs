namespace MediaRenamer.Core.Settings;

public sealed record AnimeSettings
{
    public AbsoluteNumberingMode AbsoluteNumbering { get; init; } = AbsoluteNumberingMode.ConvertToSeason;

    /// <summary>When two copies of the same episode are added, keep the v2 / REPACK one.</summary>
    public bool PreferNewerVersions { get; init; } = true;

    /// <summary>
    /// Chinese, Korean and Taiwanese animation goes into the anime library too, not only Japanese. On by default: anime
    /// libraries often hold donghua, and TMDB has no anime genre to tell them apart.
    /// </summary>
    public bool EastAsianAnimationIsAnime { get; init; } = true;
}
