namespace MediaRenamer.Core.Settings;

/// <summary>Settings → About: app updates from GitHub Releases (installed app only).</summary>
public sealed record UpdateSettings
{
    /// <summary>Look for a new version at start and once a day while running.</summary>
    public bool CheckAutomatically { get; init; } = true;

    /// <summary>Offer beta versions too. A beta always looks for betas, so it can reach the next one.</summary>
    public bool IncludePreReleases { get; init; }
}
