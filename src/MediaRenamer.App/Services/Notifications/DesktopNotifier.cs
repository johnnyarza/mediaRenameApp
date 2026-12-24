using System.Runtime.InteropServices;
using System.Windows.Threading;
using MediaRenamer.App.Services.Tray;
using Microsoft.Extensions.Logging;
using Microsoft.Toolkit.Uwp.Notifications;

namespace MediaRenamer.App.Services.Notifications;

/// <summary>
/// The app's Windows notifications (toasts): they make the usual sound, stay in the notification centre until opened or
/// dismissed, and can have buttons. Windows shows them with the exe's name and icon ("Media Renamer"). A click arrives
/// as <see cref="Clicked"/>, also when the app was closed in between: Windows starts it again for the click.
/// When Windows refuses (notifications unavailable), the tray icon's balloon is shown instead.
/// </summary>
public sealed class DesktopNotifier(TrayIcon tray, ILogger<DesktopNotifier> logger)
{
    private const string ActionKey = "action";
    private const string ValueKey = "value";

    /// <summary>The argument Windows adds when it starts the app for a click on one of its notifications.</summary>
    public const string ActivatedSwitch = "-ToastActivated";

    private Dispatcher? _ui;

    /// <summary>A notification or one of its buttons was clicked; raised on the UI thread.</summary>
    public event Action<NotificationClick>? Clicked;

    /// <summary>Starts listening for clicks; call once, on the UI thread, early at startup.</summary>
    public void Start()
    {
        _ui = Dispatcher.CurrentDispatcher;
        try
        {
            ToastNotificationManagerCompat.OnActivated += OnActivated;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Clicks on Windows notifications can't be received");
        }
    }

    /// <summary>Shows a notification.</summary>
    /// <param name="click">What a click on the notification itself does.</param>
    public void Show(string title, string text, NotificationClick click, params NotificationButton[] buttons)
    {
        try
        {
            var builder = new ToastContentBuilder()
                .AddArgument(ActionKey, click.Action)
                .AddArgument(ValueKey, click.Value)
                .AddText(title)
                .AddText(text);
            foreach (var button in buttons)
            {
                builder.AddButton(new ToastButton()
                    .SetContent(button.Label)
                    .AddArgument(ActionKey, button.Click.Action)
                    .AddArgument(ValueKey, button.Click.Value));
            }

            builder.Show();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The Windows notification couldn't be shown; using the tray icon's");
            tray.Notify(title, text, () => Clicked?.Invoke(click));
        }
    }

    // On a background thread.
    private void OnActivated(ToastNotificationActivatedEventArgsCompat e)
    {
        var arguments = ToastArguments.Parse(e.Argument);
        if (!arguments.TryGetValue(ActionKey, out var action))
        {
            action = NotificationClick.OpenApp;
        }

        var click = new NotificationClick(action, arguments.TryGetValue(ValueKey, out var value) ? value : string.Empty);
        _ui?.BeginInvoke(() => Clicked?.Invoke(click));
    }
}
