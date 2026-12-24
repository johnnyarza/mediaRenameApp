namespace MediaRenamer.Tracker.Jellyfin;

/// <summary>A Jellyfin call failed. The message is written for the user.</summary>
public sealed class JellyfinException(string message, Exception? innerException = null) : Exception(message, innerException);
