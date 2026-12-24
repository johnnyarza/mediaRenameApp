namespace MediaRenamer.Tracker.Notifications;

/// <summary>A notification couldn't be sent to ntfy; the message says why, in words for the Settings page.</summary>
public sealed class NtfyException(string message, Exception? inner = null) : Exception(message, inner);
