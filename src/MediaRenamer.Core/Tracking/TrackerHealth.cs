namespace MediaRenamer.Core.Tracking;

/// <summary>How the desktop app's link to the tracker server (and the tracker's link to Jellyfin) stands.</summary>
public enum TrackerHealth
{
    /// <summary>Not checked yet.</summary>
    Unknown,

    /// <summary>Everything works: the tracker answers and is signed in to Jellyfin.</summary>
    Connected,

    /// <summary>No tracker server in Settings.</summary>
    NotSetUp,

    /// <summary>An address is saved but no access key this Windows user can read, or the server rejected the key.</summary>
    KeyNeeded,

    /// <summary>The server is off, asleep or out of reach (away from home without the VPN).</summary>
    Unreachable,

    /// <summary>The tracker answers but isn't signed in to Jellyfin.</summary>
    JellyfinNotConnected,

    /// <summary>The tracker answers but is older than this app needs (<see cref="TrackerApiLevel"/>): pull its new image.</summary>
    TrackerOutdated,
}
