namespace MediaRenamer.App.Services.Notifications;

/// <summary>A button on a Windows notification: "Open", "Undo".</summary>
public sealed record NotificationButton(string Label, NotificationClick Click);
