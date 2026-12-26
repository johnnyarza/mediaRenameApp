using System.Net.Http;
using MediaRenamer.App.Features.History;
using MediaRenamer.App.Features.Rename;
using MediaRenamer.App.Features.Rename.Move;
using MediaRenamer.App.Features.Settings;
using MediaRenamer.App.Features.Setup;
using MediaRenamer.App.Features.Tracking;
using MediaRenamer.App.Services;
using MediaRenamer.App.Services.Layout;
using MediaRenamer.App.Services.Metadata;
using MediaRenamer.App.Services.Navigation;
using MediaRenamer.App.Services.Notifications;
using MediaRenamer.App.Services.Secrets;
using MediaRenamer.App.Services.Theming;
using MediaRenamer.App.Services.Tracker;
using MediaRenamer.App.Services.Tray;
using MediaRenamer.App.Services.Updates;
using MediaRenamer.App.Services.Watching;
using MediaRenamer.App.Shell;
using MediaRenamer.Core;
using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Music;
using MediaRenamer.Core.Renaming;
using MediaRenamer.Core.Security;
using MediaRenamer.Core.Settings;
using MediaRenamer.Core.Watching;
using MediaRenamer.Providers.AniList;
using MediaRenamer.Providers.Caching;
using MediaRenamer.Providers.MusicBrainz;
using MediaRenamer.Providers.Tags;
using MediaRenamer.Providers.Tmdb;
using MediaRenamer.Providers.Tracker;
using MediaRenamer.Providers.TvMaze;
using Microsoft.Extensions.DependencyInjection;
using Wpf.Ui;
using Wpf.Ui.Abstractions;

namespace MediaRenamer.App.Hosting;

/// <summary>
/// Every service the app uses is registered here, so App.xaml.cs stays small.
/// Each new feature adds its page and view model in <see cref="AddFeatures"/>.
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMediaRenamer(this IServiceCollection services) => services
        .AddCoreServices()
        .AddMetadata()
        .AddUiServices()
        .AddFeatures();

    /// <summary>Settings and other services that don't depend on WPF.</summary>
    private static IServiceCollection AddCoreServices(this IServiceCollection services)
    {
        services.AddSingleton<ISettingsStore>(_ => new JsonSettingsStore(AppPaths.SettingsFile));
        services.AddSingleton<SettingsService>();
        services.AddSingleton(_ => new JournalStore(AppPaths.HistoryDirectory));
        services.AddSingleton(_ => new WatchLedger(AppPaths.WatchFile));
        services.AddSingleton<IMusicTagWriter>(sp => new WatchedTagWriter(new TagLibTagWriter(), sp.GetRequiredService<WatchLedger>()));
        services.AddSingleton(sp => new RenameEngine(sp.GetRequiredService<JournalStore>(), TimeProvider.System, sp.GetRequiredService<IMusicTagWriter>()));
        services.AddSingleton<SourceFolderCleanup>();
        return services;
    }

    /// <summary>TMDB: the encrypted key, the response cache and the client.</summary>
    private static IServiceCollection AddMetadata(this IServiceCollection services)
    {
        services.AddSingleton<ISecretProtector, DpapiSecretProtector>();
        services.AddSingleton<TmdbKeyStore>();
        services.AddSingleton<ITmdbCredentials>(sp => sp.GetRequiredService<TmdbKeyStore>());
        services.AddSingleton(_ => new FileResponseCache(AppPaths.CacheDirectory, TimeSpan.FromDays(7), TimeProvider.System));
        services.AddSingleton<IResponseCache>(sp => sp.GetRequiredService<FileResponseCache>());
        services.AddSingleton(sp => new TmdbClient(
            CreateTmdbHttpClient(),
            sp.GetRequiredService<ITmdbCredentials>(),
            sp.GetRequiredService<IResponseCache>()));
        services.AddSingleton<IMetadataProvider, TmdbMetadataProvider>();
        services.AddSingleton(sp => new TvMazeClient(
            CreateSourceHttpClient(TvMazeClient.DefaultBaseAddress), sp.GetRequiredService<IResponseCache>(), TimeProvider.System));
        services.AddSingleton<IOtherSource>(sp => sp.GetRequiredService<TvMazeClient>());
        services.AddSingleton<IEpisodeSource>(sp => sp.GetRequiredService<TvMazeClient>());
        services.AddSingleton<IOtherSource>(sp => new AniListClient(
            CreateSourceHttpClient(null), sp.GetRequiredService<IResponseCache>(), TimeProvider.System));
        services.AddSingleton<OtherSourceMatcher>();
        services.AddSingleton<IMusicTagReader, TagLibTagReader>();
        services.AddSingleton<IAlbumSource>(sp => new MusicBrainzClient(
            CreateSourceHttpClient(MusicBrainzClient.DefaultBaseAddress, TimeSpan.FromSeconds(15)), sp.GetRequiredService<IResponseCache>(), TimeProvider.System));
        services.AddSingleton(_ => new MatchMemory(AppPaths.MatchesFile));
        services.AddSingleton<TrackerConnectionStore>();
        services.AddSingleton<TrackerNotifier>();
        services.AddSingleton<HandAddedLookup>();
        services.AddSingleton<TrackerHealthMonitor>();
        services.AddSingleton<TrackerNotificationPoller>();
        services.AddSingleton<TrayIcon>();
        services.AddSingleton<DesktopNotifier>();
        services.AddSingleton<FolderWatcher>();
        services.AddSingleton<WatchFolderCheck>();
        services.AddSingleton(_ => new TrackerClient(new HttpClient { Timeout = TimeSpan.FromSeconds(10) }));
        return services;
    }

    /// <summary>
    /// An HttpClient for TVmaze, AniList or MusicBrainz, kept for the app's lifetime (connections are renewed every 15
    /// minutes so DNS changes are picked up): a short timeout, as they are only asked when TMDB or the tags aren't enough.
    /// </summary>
    private static HttpClient CreateSourceHttpClient(Uri? baseAddress, TimeSpan? timeout = null) =>
        new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(15) })
        {
            BaseAddress = baseAddress,
            Timeout = timeout ?? TimeSpan.FromSeconds(10),
        };

    private static HttpClient CreateTmdbHttpClient() =>
        new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(15) })
        {
            BaseAddress = TmdbClient.DefaultBaseAddress,
            Timeout = TimeSpan.FromSeconds(20),
        };

    /// <summary>Theme, layout and the WPF-UI services (navigation, snackbars, dialogs).</summary>
    private static IServiceCollection AddUiServices(this IServiceCollection services)
    {
        services.AddSingleton<AppThemeService>();
        services.AddSingleton<LayoutService>();

        services.AddSingleton<INavigationViewPageProvider, PageProvider>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<ISnackbarService, SnackbarService>();
        services.AddSingleton<IContentDialogService, ContentDialogService>();

        services.AddSingleton<MainWindow>();
        return services;
    }

    /// <summary>One page and one view model per screen. Singletons, so a page keeps its state when you navigate away.</summary>
    private static IServiceCollection AddFeatures(this IServiceCollection services)
    {
        // Two lists with the same page: Rename (files added by hand) and Watch folder (found downloads).
        services.AddSingleton<RenamePage>();
        services.AddSingleton<WatchFolderPage>();
        services.AddSingleton<RenameLists>();
        services.AddSingleton(sp => ActivatorUtilities.CreateInstance<RenameViewModel>(sp, RenameListKind.Manual));
        services.AddKeyedSingleton(RenameViewModel.WatchKey, (sp, _) => ActivatorUtilities.CreateInstance<RenameViewModel>(sp, RenameListKind.Watch));
        services.AddTransient<RenameMatcher>(); // Each list keeps its own season cache.

        services.AddSingleton<RenameDialogs>();

        services.AddSingleton<HistoryPage>();
        services.AddSingleton<HistoryViewModel>();
        services.AddSingleton<FolderAlerts>();

        services.AddSingleton<TrackingPage>();
        services.AddSingleton<TrackingViewModel>();

        services.AddSingleton<SettingsPage>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<TrackerViewModel>();
        services.AddSingleton<DesktopViewModel>();
        services.AddSingleton<WatchViewModel>();
        services.AddSingleton<UpdatesViewModel>();
        services.AddSingleton<AppUpdater>();
        services.AddSingleton<AppExit>();
        services.AddSingleton<TmdbKeyViewModel>();
        services.AddSingleton<NamingViewModel>();
        services.AddSingleton<LibraryViewModel>();

        services.AddSingleton<SetupView>();
        services.AddSingleton<SetupViewModel>();
        return services;
    }
}
