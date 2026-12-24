using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.App.Features.Settings;
using MediaRenamer.Core.Settings;
using MediaRenamer.Providers.Tracker;
using Wpf.Ui;

namespace MediaRenamer.App.Features.Tracking;

/// <summary>
/// The tracker's web pages (library, upcoming, missing, its settings) inside the app. The page itself drives the browser;
/// this keeps the address from Settings → Tracker server and what to show when there is no page to show.
/// </summary>
public sealed partial class TrackingViewModel : ObservableObject
{
    private readonly INavigationService _navigation;

    public TrackingViewModel(SettingsService settings, INavigationService navigation)
    {
        _navigation = navigation;
        Address = TrackerClient.ParseAddress(settings.Current.Tracker.Address);
        settings.Changed += (_, s) =>
        {
            var address = TrackerClient.ParseAddress(s.Tracker.Address);
            if (address != Address)
            {
                Address = address;
            }
        };
    }

    /// <summary>The tracker's address, or null when it isn't set up yet.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAddress))]
    private Uri? _address;

    /// <summary>Why the pages can't be shown (no browser, tracker not reachable), or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblem))]
    private string? _problem;

    [ObservableProperty]
    private bool _isLoading;

    public bool HasAddress => Address is not null;

    public bool HasProblem => Problem is not null;

    /// <summary>A tracker page to open (relative address, e.g. "series/12"), asked for by a notification; null for the home page.</summary>
    public string? PendingPage { get; private set; }

    /// <summary>Raised by <see cref="OpenPage"/>: the browser opens <see cref="PendingPage"/>.</summary>
    public event EventHandler? PageRequested;

    /// <summary>Opens a tracker page on this screen (the caller shows the screen).</summary>
    public void OpenPage(string page)
    {
        PendingPage = page;
        PageRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The page to open now: the one asked for, once, else the home page.</summary>
    public Uri? TakeTarget()
    {
        var page = PendingPage;
        PendingPage = null;
        return Address is null ? null : page is null ? Address : new Uri(Address, page);
    }

    /// <summary>Raised by Retry: the page loads the address again.</summary>
    public event EventHandler? ReloadRequested;

    [RelayCommand]
    private void OpenSettings() => _navigation.Navigate(typeof(SettingsPage));

    [RelayCommand]
    private void Retry()
    {
        Problem = null;
        ReloadRequested?.Invoke(this, EventArgs.Empty);
    }
}
