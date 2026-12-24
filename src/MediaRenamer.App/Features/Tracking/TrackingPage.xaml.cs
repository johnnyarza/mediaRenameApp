using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Wpf.Ui.Abstractions.Controls;

namespace MediaRenamer.App.Features.Tracking;

public partial class TrackingPage : INavigableView<TrackingViewModel>
{
    /// <summary>Added to the browser's user agent: the tracker then shows its pages without its own side navigation.</summary>
    public const string UserAgentMark = "MediaRenamerApp";

    private bool _started;

    public TrackingPage(TrackingViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = this;
        InitializeComponent();

        Loaded += async (_, _) => await StartAsync();
        ViewModel.PropertyChanged += OnViewModelChanged;
        ViewModel.ReloadRequested += (_, _) => Open(ViewModel.Address);
        ViewModel.PageRequested += (_, _) =>
        {
            if (_started)
            {
                Open(ViewModel.TakeTarget());
            }
        };
    }

    public TrackingViewModel ViewModel { get; }

    /// <summary>Where the browser keeps its cookies (the tracker sign-in lasts 30 days), next to the app's settings.</summary>
    private static string BrowserDataFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MediaRenamer", "WebView2");

    private async Task StartAsync()
    {
        ShowState();
        if (_started || ViewModel.Address is null)
        {
            return;
        }

        _started = true;
        try
        {
            ViewModel.IsLoading = true;
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: BrowserDataFolder);
            await Browser.EnsureCoreWebView2Async(environment);
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or COMException or IOException or UnauthorizedAccessException)
        {
            _started = false;
            ViewModel.IsLoading = false;
            ViewModel.Problem = ex is WebView2RuntimeNotFoundException
                ? "The Microsoft Edge WebView2 Runtime isn't installed. Install it from Microsoft's website, or open the tracker in your browser."
                : $"The built-in browser couldn't start: {ex.Message}";
            return;
        }

        var core = Browser.CoreWebView2;
        core.Settings.UserAgent += " " + UserAgentMark;
        core.Settings.IsStatusBarEnabled = false;
        core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            OpenOutside(e.Uri);
        };
        core.NavigationStarting += (_, e) =>
        {
            // Links to other sites (TMDB) open in the usual browser; the tracker's own pages stay here.
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var target) && ViewModel.Address is { } home
                && target.Scheme.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                && Uri.Compare(target, home, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) != 0)
            {
                e.Cancel = true;
                OpenOutside(e.Uri);
            }
        };
        core.NavigationCompleted += (_, e) =>
        {
            ViewModel.IsLoading = false;
            if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
            {
                ViewModel.Problem = $"{ViewModel.Address} didn't answer ({Describe(e.WebErrorStatus)}). Check that the tracker is running on the server and that the address in Settings → Tracker server is right.";
            }
        };

        Open(ViewModel.TakeTarget());
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TrackingViewModel.Address))
        {
            ViewModel.Problem = null;
            if (_started)
            {
                Open(ViewModel.Address);
            }
            else if (IsLoaded)
            {
                _ = StartAsync();
            }
        }

        ShowState();
    }

    private void Open(Uri? address)
    {
        if (address is null || Browser.CoreWebView2 is null)
        {
            return;
        }

        ViewModel.Problem = null;
        ViewModel.IsLoading = true;
        Browser.CoreWebView2.Navigate(address.ToString());
    }

    // The browser is drawn above everything else in its area, so it is hidden while a message is shown.
    private void ShowState()
    {
        NotSetUp.Visibility = ViewModel.HasAddress ? Visibility.Collapsed : Visibility.Visible;
        Browser.Visibility = ViewModel.HasAddress && !ViewModel.HasProblem ? Visibility.Visible : Visibility.Hidden;
    }

    private static string Describe(CoreWebView2WebErrorStatus status) => status switch
    {
        CoreWebView2WebErrorStatus.HostNameNotResolved => "the server name wasn't found",
        CoreWebView2WebErrorStatus.ConnectionAborted or CoreWebView2WebErrorStatus.ConnectionReset
            or CoreWebView2WebErrorStatus.CannotConnect => "the connection was refused",
        CoreWebView2WebErrorStatus.Timeout => "it took too long",
        CoreWebView2WebErrorStatus.Disconnected => "this PC is offline",
        _ => status.ToString(),
    };

    private static void OpenOutside(string uri)
    {
        if (Uri.TryCreate(uri, UriKind.Absolute, out var target) && target.Scheme is "http" or "https")
        {
            Process.Start(new ProcessStartInfo(target.ToString()) { UseShellExecute = true });
        }
    }
}
