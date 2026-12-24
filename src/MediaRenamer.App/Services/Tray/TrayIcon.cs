using System.Windows;
using Forms = System.Windows.Forms;

namespace MediaRenamer.App.Services.Tray;

/// <summary>
/// The icon in the system tray (Windows Forms' NotifyIcon, part of .NET): Open and Exit in its menu, a double click opens
/// the window, and its balloon messages show as Windows notifications.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private Forms.NotifyIcon? _icon;
    private Action? _onNotificationClick;

    /// <summary>Open (or a double click): bring the window back.</summary>
    public event EventHandler? OpenRequested;

    /// <summary>Exit: close the app for real.</summary>
    public event EventHandler? ExitRequested;

    public bool IsVisible
    {
        get => _icon?.Visible == true;
        set
        {
            if (value)
            {
                Create().Visible = true;
            }
            else if (_icon is not null)
            {
                _icon.Visible = false;
            }
        }
    }

    /// <summary>Shows a Windows notification from the tray icon (it must be visible).</summary>
    /// <param name="onClick">Run when the notification is clicked.</param>
    public void Notify(string title, string text, Action? onClick = null)
    {
        if (!IsVisible)
        {
            return;
        }

        _onNotificationClick = onClick;
        _icon!.ShowBalloonTip(10_000, title, text, Forms.ToolTipIcon.None);
    }

    private Forms.NotifyIcon Create()
    {
        if (_icon is not null)
        {
            return _icon;
        }

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open Media Renamer", null, (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

        _icon = new Forms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Media Renamer",
            ContextMenuStrip = menu,
        };
        _icon.DoubleClick += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
        _icon.BalloonTipClicked += (_, _) => (_onNotificationClick ?? (() => OpenRequested?.Invoke(this, EventArgs.Empty)))();
        return _icon;
    }

    // The same icon as the window and the .exe, from the app's resources.
    private static System.Drawing.Icon LoadIcon()
    {
        var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/AppIcon.ico"));
        using var stream = resource!.Stream;
        return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
    }

    public void Dispose()
    {
        if (_icon is not null)
        {
            _icon.Visible = false;
            _icon.ContextMenuStrip?.Dispose();
            _icon.Dispose();
            _icon = null;
        }
    }
}
