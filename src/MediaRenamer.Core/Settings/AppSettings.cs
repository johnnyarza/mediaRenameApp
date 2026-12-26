namespace MediaRenamer.Core.Settings;

/// <summary>
/// User settings saved to settings.json. Add new settings with a sensible default
/// so older settings files keep loading.
/// </summary>
public sealed record AppSettings
{
    /// <summary>False until the first-run setup is finished.</summary>
    public bool HasCompletedSetup { get; init; }

    public ThemePreference Theme { get; init; } = ThemePreference.Dark;

    /// <summary>When a folder is added to the rename list, also look inside its subfolders.</summary>
    public bool IncludeSubfolders { get; init; } = true;

    /// <summary>The TMDB API key or read access token, encrypted with <see cref="Security.ISecretProtector"/>. Null until entered.</summary>
    public string? TmdbKeyProtected { get; init; }

    public NamingSettings Naming { get; init; } = new();

    public AnimeSettings Anime { get; init; } = new();

    public MusicSettings Music { get; init; } = new();

    public FileSettings Files { get; init; } = new();

    public LibrarySettings Library { get; init; } = new();

    public TrackerSettings Tracker { get; init; } = new();

    public DesktopSettings Desktop { get; init; } = new();

    public WatchSettings Watch { get; init; } = new();

    public UpdateSettings Updates { get; init; } = new();
}
