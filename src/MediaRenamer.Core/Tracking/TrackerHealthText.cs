namespace MediaRenamer.Core.Tracking;

/// <summary>What the app says about a <see cref="TrackerHealth"/>: the line in the menu and the note in the Move dialog.</summary>
public static class TrackerHealthText
{
    /// <summary>Short line at the bottom of the menu; null when there is nothing to say.</summary>
    public static string? MenuLabel(TrackerHealth health) => health switch
    {
        TrackerHealth.NotSetUp => "Tracker not set up",
        TrackerHealth.KeyNeeded => "Tracker key needed",
        TrackerHealth.Unreachable => "Tracker offline",
        TrackerHealth.JellyfinNotConnected => "Jellyfin not connected",
        TrackerHealth.TrackerOutdated => "Tracker needs updating",
        _ => null,
    };

    /// <summary>The menu line's tooltip: what it means and where to fix it.</summary>
    public static string? MenuToolTip(TrackerHealth health) => health switch
    {
        TrackerHealth.NotSetUp => "No tracker server is set up. Optional: it keeps track of your library and watched episodes. Click to set it up.",
        TrackerHealth.KeyNeeded => "The tracker server needs its access key on this PC. Click to enter it.",
        TrackerHealth.Unreachable => "Can't reach the tracker server. It may be off, or you're away from home. Click to check the address.",
        TrackerHealth.JellyfinNotConnected => "The tracker isn't signed in to Jellyfin, so watched episodes aren't synced. Click to sign in.",
        TrackerHealth.TrackerOutdated =>
            $"The tracker server is older than this version of the app, so some things may not work. {TrackerApiLevel.HowToUpdate}",
        _ => null,
    };

    /// <summary>Note in the Move dialog: what the missing link means for this move. Null when all is well or not known.</summary>
    public static string? MoveNote(TrackerHealth health) => health switch
    {
        TrackerHealth.NotSetUp =>
            "No tracker server is set up, so shows you added by hand aren't checked and watched episodes aren't protected during the move. Set one up in Settings → Tracker server.",
        TrackerHealth.KeyNeeded =>
            "The tracker server needs its access key on this PC, so shows you added by hand aren't checked. Enter it in Settings → Tracker server.",
        TrackerHealth.Unreachable =>
            "Can't reach the tracker server, so shows you added by hand aren't checked. The tracker catches up with this move at its next scan.",
        TrackerHealth.JellyfinNotConnected =>
            "The tracker isn't signed in to Jellyfin, so watched episodes aren't synced or protected during the move. Sign in under Settings → Tracker server.",
        TrackerHealth.TrackerOutdated =>
            "The tracker server is older than this version of the app. The move works, but update the tracker on the server soon (Settings → Tracker server says how).",
        _ => null,
    };

    /// <summary>
    /// The note at the top of Settings → Tracker server, where the menu line leads: what is wrong and what to do there.
    /// Null when all is well, not known, or no server is set up (the card itself explains that).
    /// </summary>
    public static string? SettingsNote(TrackerHealth health) => health switch
    {
        TrackerHealth.KeyNeeded =>
            "The tracker server needs its access key on this PC, or it refused the one saved. Enter the key from the server's .env file and press Test and save.",
        TrackerHealth.Unreachable =>
            "Can't reach the tracker server at the address below. It may be off or asleep, or you're away from home without the VPN. Check the address and press Test and save.",
        TrackerHealth.JellyfinNotConnected =>
            "The tracker isn't signed in to Jellyfin, so watched episodes aren't synced. Sign in under Jellyfin below, with an administrator.",
        TrackerHealth.TrackerOutdated =>
            $"The tracker server on your NAS is older than this version of the app, so some things may not work. {TrackerApiLevel.HowToUpdate} Then press Check again.",
        _ => null,
    };

    /// <summary>True when the state is worth a warning colour (something set up has stopped working).</summary>
    public static bool IsProblem(TrackerHealth health) =>
        health is TrackerHealth.KeyNeeded or TrackerHealth.Unreachable or TrackerHealth.JellyfinNotConnected
            or TrackerHealth.TrackerOutdated;
}
