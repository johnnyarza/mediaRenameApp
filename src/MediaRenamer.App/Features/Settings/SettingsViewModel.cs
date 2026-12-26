using System.Diagnostics;
using System.IO;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.App.Services.Theming;
using MediaRenamer.Core;
using MediaRenamer.Core.Files;
using MediaRenamer.Core.Settings;
using MediaRenamer.Providers.Caching;

namespace MediaRenamer.App.Features.Settings;

/// <summary>
/// The Settings page. Bigger cards have their own view models (<see cref="TmdbKey"/>, <see cref="Naming"/>,
/// <see cref="Library"/>); the small settings live here. Every change is saved at once.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private readonly AppThemeService _theme;
    private readonly FileResponseCache _cache;
    private readonly bool _isLoading;

    public SettingsViewModel(
        SettingsService settings,
        AppThemeService theme,
        FileResponseCache cache,
        TmdbKeyViewModel tmdbKey,
        NamingViewModel naming,
        LibraryViewModel library,
        TrackerViewModel tracker,
        DesktopViewModel desktop,
        WatchViewModel watch,
        UpdatesViewModel updates)
    {
        Updates = updates;
        _settings = settings;
        _theme = theme;
        _cache = cache;
        TmdbKey = tmdbKey;
        Naming = naming;
        Library = library;
        Tracker = tracker;
        Desktop = desktop;
        Watch = watch;

        _isLoading = true;
        var current = settings.Current;
        SelectedTheme = current.Theme;
        AbsoluteNumbering = current.Anime.AbsoluteNumbering;
        PreferNewerVersions = current.Anime.PreferNewerVersions;
        EastAsianAnimationIsAnime = current.Anime.EastAsianAnimationIsAnime;
        WriteMusicTags = current.Music.WriteTags;
        VideoExtensions = current.Files.VideoExtensions;
        SidecarExtensions = current.Files.SidecarExtensions;
        MusicExtensions = current.Files.MusicExtensions;
        _isLoading = false;
    }

    public TmdbKeyViewModel TmdbKey { get; }

    public NamingViewModel Naming { get; }

    public LibraryViewModel Library { get; }

    public TrackerViewModel Tracker { get; }

    public WatchViewModel Watch { get; }

    /// <summary>Settings → About → Updates.</summary>
    public UpdatesViewModel Updates { get; }

    public DesktopViewModel Desktop { get; }

    // Appearance

    public IReadOnlyList<ThemePreference> Themes { get; } = Enum.GetValues<ThemePreference>();

    [ObservableProperty]
    private ThemePreference _selectedTheme;

    partial void OnSelectedThemeChanged(ThemePreference value)
    {
        if (_isLoading)
        {
            return;
        }

        _theme.Apply(value);
        _settings.Update(s => s with { Theme = value });
    }

    // Anime

    [ObservableProperty]
    private AbsoluteNumberingMode _absoluteNumbering;

    [ObservableProperty]
    private bool _preferNewerVersions;

    partial void OnAbsoluteNumberingChanged(AbsoluteNumberingMode value) => SaveAnime();

    partial void OnPreferNewerVersionsChanged(bool value) => SaveAnime();

    [ObservableProperty]
    private bool _eastAsianAnimationIsAnime;

    partial void OnEastAsianAnimationIsAnimeChanged(bool value) => SaveAnime();

    /// <summary>Settings → Music: write MusicBrainz's tags to albums found there.</summary>
    [ObservableProperty]
    private bool _writeMusicTags;

    partial void OnWriteMusicTagsChanged(bool value)
    {
        if (!_isLoading)
        {
            _settings.Update(s => s with { Music = s.Music with { WriteTags = value } });
        }
    }

    private void SaveAnime()
    {
        if (!_isLoading)
        {
            _settings.Update(s => s with
            {
                Anime = new AnimeSettings
                {
                    AbsoluteNumbering = AbsoluteNumbering,
                    PreferNewerVersions = PreferNewerVersions,
                    EastAsianAnimationIsAnime = EastAsianAnimationIsAnime,
                },
            });
        }
    }

    // Files

    [ObservableProperty]
    private string _videoExtensions = string.Empty;

    [ObservableProperty]
    private string _sidecarExtensions = string.Empty;

    [ObservableProperty]
    private string? _videoExtensionsError;

    [ObservableProperty]
    private string? _sidecarExtensionsError;

    [ObservableProperty]
    private string _musicExtensions = string.Empty;

    [ObservableProperty]
    private string? _musicExtensionsError;

    partial void OnMusicExtensionsChanged(string value) => SaveFiles();

    partial void OnVideoExtensionsChanged(string value) => SaveFiles();

    partial void OnSidecarExtensionsChanged(string value) => SaveFiles();

    private void SaveFiles()
    {
        if (_isLoading)
        {
            return;
        }

        VideoExtensionsError = ExtensionList.Validate(VideoExtensions);
        SidecarExtensionsError = ExtensionList.Validate(SidecarExtensions);
        MusicExtensionsError = ExtensionList.Validate(MusicExtensions, allowEmpty: true);
        if (VideoExtensionsError is null && SidecarExtensionsError is null && MusicExtensionsError is null)
        {
            _settings.Update(s => s with
            {
                Files = s.Files with
                {
                    VideoExtensions = ExtensionList.Normalize(VideoExtensions),
                    SidecarExtensions = ExtensionList.Normalize(SidecarExtensions),
                    MusicExtensions = ExtensionList.Normalize(MusicExtensions),
                },
            });
        }
    }

    // TMDB cache

    [ObservableProperty]
    private string _cacheSummary = string.Empty;

    /// <summary>Re-reads the cache size; called whenever the page is shown.</summary>
    public void RefreshCacheSize()
    {
        var megabytes = _cache.GetSize() / (1024.0 * 1024.0);
        CacheSummary = megabytes < 0.05
            ? "Empty. Show data is saved here for 7 days after it's downloaded."
            : $"{megabytes:0.0} MB. Show data is refreshed after 7 days.";
    }

    [RelayCommand]
    private void ClearCache()
    {
        _cache.Clear();
        RefreshCacheSize();
    }

    // About

    /// <summary>What the app needs around it, for Settings → About: Windows, .NET, and the Jellyfin the tracker accepts.</summary>
    public string WorksWith { get; } =
        $"Windows 10 or 11 with the .NET 10 Desktop Runtime. Names files for Jellyfin; the optional tracker needs {Core.Tracking.JellyfinSupport.Range}.";

    public string AppVersion { get; } =
        Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "unknown";

    public string DataFolder => AppPaths.DataDirectory;

    [RelayCommand]
    private void OpenDataFolder()
    {
        Directory.CreateDirectory(DataFolder);
        Process.Start(new ProcessStartInfo { FileName = DataFolder, UseShellExecute = true });
    }

    public string LogFolder => AppPaths.LogDirectory;

    [RelayCommand]
    private void OpenLogFolder()
    {
        Directory.CreateDirectory(LogFolder);
        Process.Start(new ProcessStartInfo { FileName = LogFolder, UseShellExecute = true });
    }
}
