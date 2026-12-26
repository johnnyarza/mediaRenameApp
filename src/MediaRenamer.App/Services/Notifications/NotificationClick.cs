namespace MediaRenamer.App.Services.Notifications;

/// <summary>
/// What a click on a Windows notification, or on one of its buttons, asks for. It travels inside the notification, so a
/// click from the notification centre after the app was closed still says what to open.
/// </summary>
/// <param name="Action">One of the constants below.</param>
/// <param name="Value">A batch id for <see cref="Undo"/> and <see cref="History"/>, a tracker page for <see cref="TrackerPage"/>.</param>
public sealed record NotificationClick(string Action, string Value = "")
{
    /// <summary>Show the window.</summary>
    public const string OpenApp = "open";

    /// <summary>Open the Watch folder page.</summary>
    public const string WatchFolder = "watch";

    /// <summary>Undo a batch the watch folder renamed and moved.</summary>
    public const string Undo = "undo";

    /// <summary>Open History at a batch (a source folder came back).</summary>
    public const string History = "history";

    /// <summary>Restart to install the downloaded update.</summary>
    public const string Update = "update";

    /// <summary>Open a tracker page in the Tracker screen.</summary>
    public const string TrackerPage = "tracker";

    public static NotificationClick Open { get; } = new(OpenApp);
}
